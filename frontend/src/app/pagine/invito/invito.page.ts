import { HttpErrorResponse } from '@angular/common/http';
import { Component, Injector, type OnInit, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { IonButton, IonContent, IonSpinner, IonText } from '@ionic/angular';
import { filter, firstValueFrom } from 'rxjs';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AuthService } from '../../core/auth.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { prendiInvitoInSospeso, salvaInvitoInSospeso } from '../../core/invito-in-sospeso';
import type { AnteprimaInvito } from '../../core/modelli';
import { SbloccoService } from '../../core/sblocco.service';
import { SessioneService } from '../../core/sessione.service';

/** Pagina del link di invito (`/invito/:codice`): anteprima, accettazione o rifiuto. */
@Component({
  selector: 'app-invito',
  imports: [IonContent, IonButton, IonSpinner, IonText],
  template: ` <ion-content class="ion-padding">
    <div class="contenitore">
      <h1>Invito</h1>
      @if (nonValido()) {
        <p data-testid="non-valido">Invito non più valido: chiedi un nuovo link all'amministratore.</p>
        <ion-button expand="block" (click)="chiudi()" data-testid="chiudi">Continua</ion-button>
      } @else if (anteprima(); as a) {
        <p data-testid="anteprima">
          <strong>{{ a.invitanteNome }}</strong> ti invita in <strong>{{ a.ragioneSociale }}</strong> come
          <strong>{{ a.nomeDipendente }}</strong>
        </p>
        @if (errore()) {
          <ion-text color="danger"
            ><p data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        @if (a.giaCollegato) {
          <ion-button expand="block" (click)="apri()" [disabled]="inCorso()" data-testid="apri">Apri</ion-button>
        } @else {
          <ion-button expand="block" (click)="accetta()" [disabled]="inCorso()" data-testid="accetta"
            >Accetta</ion-button
          >
          <ion-button
            expand="block"
            fill="clear"
            color="medium"
            (click)="chiudi()"
            [disabled]="inCorso()"
            data-testid="rifiuta"
          >
            Non sono io
          </ion-button>
        }
      } @else if (errore()) {
        <ion-text color="danger"
          ><p data-testid="errore">{{ errore() }}</p></ion-text
        >
        <ion-button expand="block" (click)="carica()" data-testid="riprova">Riprova</ion-button>
        <ion-button expand="block" fill="clear" color="medium" (click)="chiudi()">Chiudi</ion-button>
      } @else {
        <ion-spinner name="dots" />
      }
    </div>
  </ion-content>`,
  styles: `
    .contenitore {
      max-width: 420px;
      margin: 0 auto;
    }
  `,
})
export class InvitoPage implements OnInit {
  private readonly api = inject(AnagraficheService);
  private readonly auth = inject(AuthService);
  private readonly sblocco = inject(SbloccoService);
  private readonly sessione = inject(SessioneService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);

  /** Parametro della rotta. */
  readonly codice = input.required<string>();
  readonly anteprima = signal<AnteprimaInvito | null>(null);
  readonly nonValido = signal(false);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  async ngOnInit(): Promise<void> {
    await this.auth.pronto;
    if (!this.auth.autenticato) {
      await salvaInvitoInSospeso(this.codice());
      await this.router.navigateByUrl('/login', { replaceUrl: true });
      return;
    }
    // L'invito è arrivato a destinazione: non deve riportare qui chi poi lo rifiuta.
    await prendiInvitoInSospeso();
    // Con lo sblocco biometrico attivo non si legge né si accetta nulla finché l'app è bloccata.
    await firstValueFrom(toObservable(this.sblocco.bloccato, { injector: this.injector }).pipe(filter((b) => !b)));
    await this.carica();
  }

  async carica(): Promise<void> {
    this.errore.set('');
    try {
      this.anteprima.set(await this.api.anteprimaInvito(this.codice()));
    } catch (e) {
      this.gestisci(e);
    }
  }

  accetta(): Promise<void> {
    return this.esegui(async () => this.entra((await this.api.accettaInvito(this.codice())).aziendaId));
  }

  apri(): Promise<void> {
    return this.esegui(() => this.entra(this.anteprima()!.aziendaId));
  }

  /** Alla scheda iniziale; chi non ha aziende finisce su "Account non abilitato" (authGuard). */
  chiudi(): Promise<boolean> {
    return this.router.navigateByUrl('/', { replaceUrl: true });
  }

  /** Rilegge `/me`, passa all'azienda dell'invito e apre la sua scheda iniziale. */
  private async entra(aziendaId: number) {
    await this.sessione.carica();
    await this.azienda.imposta(aziendaId);
    await this.chiudi();
  }

  private async esegui(azione: () => Promise<unknown>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.gestisci(e);
    } finally {
      this.inCorso.set(false);
    }
  }

  private gestisci(e: unknown) {
    if (e instanceof HttpErrorResponse && e.status === 410) this.nonValido.set(true);
    else this.errore.set(messaggioErroreApi(e));
  }
}

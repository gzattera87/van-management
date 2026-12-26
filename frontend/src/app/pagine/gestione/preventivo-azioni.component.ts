import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { IonButton, IonText } from '@ionic/angular';

import { CommesseService, commessaEsistente } from '../../core/commesse.service';
import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { dataOraIt, euro, oggiIso } from '../../core/formati';
import { PreventiviService, type InvioPreventivo, type Preventivo } from '../../core/preventivi.service';
import { Scheda } from '../../shared/scheda';

import { InvioEmailComponent } from './invio-email.component';

/** Anteprima e PDF, invio, accettazione, rifiuto, revisione, duplicazione, eliminazione e invio per email. */
@Component({
  selector: 'app-preventivo-azioni',
  imports: [FormsModule, IonButton, IonText, InvioEmailComponent],
  template: `
    <div class="azioni">
      <ion-button fill="outline" [disabled]="inCorso()" (click)="pdf()" data-testid="pdf">
        {{ p().stato === 'Bozza' ? 'Anteprima PDF' : 'Scarica PDF' }}
      </ion-button>
      @if (p().stato !== 'Bozza') {
        <ion-button fill="outline" [disabled]="inCorso()" (click)="scriviEmail()" data-testid="email">
          Scrivi email
        </ion-button>
      }
      @if (p().stato === 'Bozza') {
        <ion-button [disabled]="inCorso()" (click)="invia()" data-testid="invia">Invia</ion-button>
      }
      @if (accettabile()) {
        <ion-button color="success" [disabled]="inCorso()" (click)="apri('accetta')" data-testid="accetta">
          Accetta
        </ion-button>
      }
      @if (p().stato === 'Inviato') {
        <ion-button color="medium" [disabled]="inCorso()" (click)="apri('rifiuta')" data-testid="rifiuta">
          Rifiuta
        </ion-button>
      }
      @if (p().stato === 'Accettato' && !p().commessaId) {
        <ion-button color="success" [disabled]="inCorso()" (click)="apriCommessa()" data-testid="apri-commessa">
          Apri commessa
        </ion-button>
      }
      @if (p().stato === 'Inviato' || p().stato === 'Rifiutato') {
        <ion-button fill="outline" [disabled]="inCorso()" (click)="revisiona()" data-testid="revisione">
          Crea revisione
        </ion-button>
      }
      <ion-button fill="clear" [disabled]="inCorso()" (click)="duplica()" data-testid="duplica">Duplica</ion-button>
      @if (p().stato === 'Bozza') {
        <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
          Elimina
        </ion-button>
      }
    </div>

    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-azione">{{ errore() }}</p></ion-text
      >
    }

    @if (scrive()) {
      <app-invio-email [preventivoId]="p().id" (inviata)="registrata($event)" (chiusa)="scrive.set(false)" />
    }
    @if (p().invii?.length) {
      <section data-testid="invii">
        <h2>Invii per email</h2>
        <ul>
          @for (i of p().invii; track i.id) {
            <li data-testid="invio">
              {{ dataOra(i.inviatoIl) }} a {{ i.destinatario }} · {{ i.oggetto }}
              @if (i.inviatoDa) {
                · {{ i.inviatoDa }}
              }
            </li>
          }
        </ul>
      </section>
    }
    @if (pannello() === 'accetta') {
      <form class="pannello" (ngSubmit)="accetta()" data-testid="pannello-accetta">
        <label>
          Data di accettazione
          <input type="date" name="data" [(ngModel)]="data" />
        </label>
        @if (opzioni().length) {
          <fieldset>
            <legend>Opzioni scelte dal cliente</legend>
            @for (s of opzioni(); track s.id) {
              <label class="riga">
                <input
                  type="checkbox"
                  [name]="'opzione-' + s.id"
                  [checked]="scelte().has(s.id)"
                  (change)="scegli(s.id)"
                  data-testid="opzione"
                />
                {{ s.titolo || 'Opzione' }} ({{ euro(s.importo) }})
              </label>
            }
          </fieldset>
        }
        @if (p().scaduto) {
          <label class="riga">
            <input type="checkbox" name="scaduto" [(ngModel)]="confermaScaduto" data-testid="conferma-scaduto" />
            Il preventivo è scaduto: lo accetto comunque
          </label>
        }
        <ion-button
          type="submit"
          [disabled]="inCorso() || (p().scaduto && !confermaScaduto)"
          data-testid="accetta-conferma"
        >
          Conferma accettazione
        </ion-button>
        <ion-button fill="clear" (click)="pannello.set(null)">Annulla</ion-button>
      </form>
    }
    @if (pannello() === 'rifiuta') {
      <form class="pannello" (ngSubmit)="rifiuta()">
        <label>
          Motivo (facoltativo)
          <input name="motivo" maxlength="500" [(ngModel)]="motivo" />
        </label>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="rifiuta-conferma">Conferma rifiuto</ion-button>
        <ion-button fill="clear" (click)="pannello.set(null)">Annulla</ion-button>
      </form>
    }
  `,
  styles: `
    .azioni {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
    }
    .pannello {
      border: 1px solid var(--ion-border-color, #ddd);
      border-radius: 8px;
      padding: 12px;
      max-width: 520px;
    }
    h2 {
      font-size: 1rem;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      margin-bottom: 8px;
    }
    label.riga {
      flex-direction: row;
      align-items: center;
    }
    fieldset {
      border: 0;
      padding: 0;
    }
  `,
})
export class PreventivoAzioniComponent extends Scheda {
  private readonly api = inject(PreventiviService);
  private readonly apiCommesse = inject(CommesseService);
  private readonly router = inject(Router);

  readonly p = input.required<Preventivo>();
  /** Salva le modifiche in sospeso: false se non ci è riuscito, e allora l'azione non parte. */
  readonly prima = input.required<() => Promise<boolean>>();
  readonly aggiornato = output<Preventivo>();

  readonly pannello = signal<'accetta' | 'rifiuta' | null>(null);
  readonly scelte = signal(new Set<number>());
  data = oggiIso();
  confermaScaduto = false;
  motivo = '';
  readonly euro = euro;
  readonly dataOra = dataOraIt;
  /** La finestra di invio è aperta. */
  readonly scrive = signal(false);

  readonly accettabile = computed(
    () => this.p().stato === 'Inviato' || (this.p().stato === 'Bozza' && this.p().rapido),
  );
  readonly opzioni = computed(() => this.p().sezioni.filter((s) => s.facoltativa));

  apri(quale: 'accetta' | 'rifiuta'): void {
    this.scelte.set(
      new Set(
        this.p()
          .sezioni.filter((s) => s.selezionata)
          .map((s) => s.id),
      ),
    );
    this.confermaScaduto = false;
    this.errore.set('');
    this.pannello.set(quale);
  }

  scegli(id: number): void {
    this.scelte.update((s) => {
      const nuove = new Set(s);
      if (!nuove.delete(id)) nuove.add(id);
      return nuove;
    });
  }

  private async fai(azione: () => Promise<void>): Promise<void> {
    if (!(await this.prima()())) {
      this.errore.set('Prima vanno salvate le modifiche: controlla lo stato del salvataggio');
      return;
    }
    await this.esegui(azione);
  }

  async scriviEmail(): Promise<void> {
    await this.fai(async () => this.scrive.set(true));
  }
  registrata(invio: InvioPreventivo): void {
    this.aggiornato.emit({ ...this.p(), invii: [invio, ...(this.p().invii ?? [])] });
  }
  async pdf(): Promise<void> {
    // La finestra si apre subito, finché il browser la lega al tocco: l'indirizzo firmato arriva dopo.
    const finestra = this.p().stato === 'Bozza' ? null : window.open('', '_blank');
    await this.fai(async () => {
      const r = await this.api.pdf(this.p().id);
      if ('file' in r) {
        finestra?.close();
        scaricaFile(r.file);
      } else if (finestra) finestra.location.href = r.url;
      else window.location.assign(r.url);
    });
  }

  async invia(): Promise<void> {
    if (!(await this.conferma('Dopo l’invio il preventivo non si modifica più. Procedere?', 'Invia'))) return;
    await this.fai(async () => {
      this.aggiornato.emit(await this.api.invia(this.p().id, this.p().xmin));
      await this.avvisa('Preventivo inviato: per spedirlo al cliente usa “Scrivi email”');
    });
  }

  async accetta(): Promise<void> {
    await this.fai(async () => {
      this.aggiornato.emit(
        await this.api.accetta(this.p().id, {
          data: this.data,
          sezioniSelezionate: [...this.scelte()],
          confermaScaduto: this.confermaScaduto,
        }),
      );
      this.pannello.set(null);
      await this.avvisa('Preventivo accettato');
    });
  }

  async rifiuta(): Promise<void> {
    await this.fai(async () => {
      this.aggiornato.emit(await this.api.rifiuta(this.p().id, this.motivo.trim() || null));
      this.pannello.set(null);
    });
  }

  /** Un preventivo rapido apre di norma un Intervento, gli altri un Allestimento. */
  async apriCommessa(): Promise<void> {
    const p = this.p();
    try {
      this.errore.set('');
      this.inCorso.set(true);
      const c = await this.apiCommesse.apri({ tipo: p.rapido ? 'Intervento' : 'Allestimento', preventivoId: p.id });
      await this.router.navigate(['/gestione/commesse', c.id]);
    } catch (e) {
      const esistente = commessaEsistente(e);
      if (esistente) await this.router.navigate(['/gestione/commesse', esistente]);
      else this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async revisiona(): Promise<void> {
    await this.fai(async () => {
      const nuovo = await this.api.revisione(this.p().id);
      await this.router.navigate(['/gestione/preventivi', nuovo.id]);
    });
  }

  async duplica(): Promise<void> {
    await this.fai(async () => {
      const nuovo = await this.api.duplica(this.p().id);
      await this.router.navigate(['/gestione/preventivi', nuovo.id]);
      await this.avvisa('Preventivo duplicato');
    });
  }

  async elimina(): Promise<void> {
    if (!(await this.conferma('Eliminare questa bozza?'))) return;
    await this.esegui(async () => {
      await this.api.elimina(this.p().id);
      await this.router.navigateByUrl('/gestione/preventivi', { replaceUrl: true });
    });
  }
}

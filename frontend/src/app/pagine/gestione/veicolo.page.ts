import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonText,
  IonTextarea,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import { dataIt, oggiIso } from '../../core/formati';
import { SoggettiService } from '../../core/soggetti.service';
import {
  VeicoliService,
  veicoloEsistente,
  veicoloVuoto,
  type PeriodoProprieta,
  type Veicolo,
  type VeicoloInput,
} from '../../core/veicoli.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { Scheda } from '../../shared/scheda';

import { CommesseCollegateComponent } from './commesse-collegate.component';
import { PreventiviCollegatiComponent } from './preventivi-collegati.component';

@Component({
  selector: 'app-veicolo',
  imports: [
    FormsModule,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonLabel,
    IonInput,
    IonTextarea,
    IonToggle,
    IonButton,
    IonText,
    CampoRicercaComponent,
    PreventiviCollegatiComponent,
    CommesseCollegateComponent,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/gestione/veicoli" text="Elenco" /></ion-buttons>
        <ion-title>{{ titolo() }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (esistente(); as id) {
        <ion-button size="small" fill="outline" [routerLink]="['/gestione/veicoli', id]" data-testid="apri-esistente">
          Apri il veicolo esistente
        </ion-button>
      }
      @if (form(); as f) {
        @if (veicolo(); as v) {
          <p>
            Proprietario:
            <a [routerLink]="['/gestione/soggetti', v.proprietarioId]" data-testid="proprietario">{{
              v.proprietario
            }}</a>
          </p>
          @if (v.portataKg !== null) {
            <p data-testid="portata">
              Portata disponibile: <strong>{{ v.portataKg }} kg</strong>
            </p>
          }
        }
        <form (ngSubmit)="salva(f)">
          @if (!veicolo()) {
            <app-campo-ricerca
              etichetta="Proprietario"
              [cerca]="cerca"
              (scelta)="f.proprietarioId = $event?.id ?? null"
              data-testid="campo-proprietario"
            />
          }
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Targa"
                labelPlacement="floating"
                name="targa"
                maxlength="15"
                [(ngModel)]="f.targa"
                data-testid="campo-targa"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Telaio"
                labelPlacement="floating"
                name="telaio"
                maxlength="20"
                [(ngModel)]="f.telaio"
                data-testid="campo-telaio"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Marca"
                labelPlacement="floating"
                name="marca"
                maxlength="60"
                [(ngModel)]="f.marca"
                data-testid="campo-marca"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Modello"
                labelPlacement="floating"
                name="modello"
                maxlength="60"
                [(ngModel)]="f.modello"
                data-testid="campo-modello"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Allestimento di base (es. L3H2)"
                labelPlacement="floating"
                name="versione"
                maxlength="60"
                [(ngModel)]="f.versione"
              />
            </ion-item>
            <ion-item>
              <ion-input label="Anno" labelPlacement="floating" name="anno" type="number" [(ngModel)]="f.anno" />
            </ion-item>
            <ion-item>
              <ion-input
                label="Massa massima (kg)"
                labelPlacement="floating"
                name="massaMassimaKg"
                type="number"
                min="1"
                [(ngModel)]="f.massaMassimaKg"
                data-testid="campo-massa-massima"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Massa in ordine di marcia (kg)"
                labelPlacement="floating"
                name="massaInOrdineDiMarciaKg"
                type="number"
                min="1"
                [(ngModel)]="f.massaInOrdineDiMarciaKg"
                data-testid="campo-massa-marcia"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Posti omologati"
                labelPlacement="floating"
                name="postiOmologati"
                type="number"
                min="1"
                [(ngModel)]="f.postiOmologati"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Lunghezza (mm)"
                labelPlacement="floating"
                name="lunghezzaMm"
                type="number"
                min="2000"
                max="15000"
                [(ngModel)]="f.lunghezzaMm"
                data-testid="campo-lunghezza"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Prima immatricolazione"
                labelPlacement="stacked"
                name="primaImmatricolazione"
                type="date"
                [(ngModel)]="f.primaImmatricolazione"
                data-testid="campo-immatricolazione"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Chilometri"
                labelPlacement="floating"
                name="chilometri"
                type="number"
                min="0"
                [(ngModel)]="f.chilometri"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Chilometri rilevati il"
                labelPlacement="stacked"
                name="chilometriAl"
                type="date"
                [(ngModel)]="f.chilometriAl"
              />
            </ion-item>
            <ion-item>
              <ion-textarea
                label="Note"
                labelPlacement="floating"
                name="note"
                maxlength="2000"
                [autoGrow]="true"
                [(ngModel)]="f.note"
              />
            </ion-item>
            @if (veicolo()) {
              <ion-item><ion-toggle name="attivo" [(ngModel)]="f.attivo">Attivo</ion-toggle></ion-item>
            }
          </ion-list>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          @if (veicolo()) {
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
              Elimina
            </ion-button>
          }
        </form>
      }

      @if (veicolo(); as v) {
        <h2>Proprietari</h2>
        <ion-list>
          @for (p of v.storico; track $index) {
            <ion-item data-testid="periodo">
              <ion-label class="ion-text-wrap">
                <h3>
                  <a [routerLink]="['/gestione/soggetti', p.soggettoId]">{{ p.proprietario }}</a>
                </h3>
                <p>{{ periodo(p) }}</p>
              </ion-label>
            </ion-item>
          }
        </ion-list>
        @if (passaggio(); as p) {
          <form (ngSubmit)="registraPassaggio()">
            <app-campo-ricerca
              etichetta="Nuovo proprietario"
              [cerca]="cerca"
              (scelta)="p.proprietario = $event"
              data-testid="campo-nuovo-proprietario"
            />
            <ion-list>
              <ion-item>
                <ion-input
                  label="Dal"
                  labelPlacement="stacked"
                  name="dal"
                  type="date"
                  [(ngModel)]="p.dal"
                  data-testid="campo-dal"
                />
              </ion-item>
            </ion-list>
            <ion-button type="submit" [disabled]="inCorso()" data-testid="passaggio-salva">Registra</ion-button>
            <ion-button fill="clear" (click)="passaggio.set(null)">Annulla</ion-button>
          </form>
        } @else {
          <ion-button fill="outline" (click)="nuovoPassaggio()" data-testid="passaggio-nuovo">
            Passaggio di proprietà
          </ion-button>
        }
        <app-preventivi-collegati [veicoloId]="v.id" [soggettoId]="v.proprietarioId ?? undefined" />
        <app-commesse-collegate [veicoloId]="v.id" [soggettoId]="v.proprietarioId ?? undefined" />
      }
    </ion-content>
  `,
})
export class VeicoloPage extends Scheda implements OnInit {
  private readonly api = inject(VeicoliService);
  private readonly soggetti = inject(SoggettiService);
  private readonly router = inject(Router);

  /** Parametro della rotta; assente per un nuovo veicolo. */
  readonly id = input<string>();
  readonly veicolo = signal<Veicolo | null>(null);
  readonly form = signal<VeicoloInput | null>(null);
  readonly esistente = signal<number | null>(null);
  readonly passaggio = signal<{ proprietario: Voce | null; dal: string } | null>(null);

  readonly cerca = async (q: string): Promise<Voce[]> =>
    (await this.soggetti.soggetti({ q, ordina: '', pagina: 1, disattivati: false })).elementi.map((s) => ({
      id: s.id,
      etichetta: s.nomeCompleto,
    }));

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    if (!id) {
      this.form.set(veicoloVuoto());
      return;
    }
    await this.esegui(async () => this.mostra(await this.api.veicolo(id)));
  }

  titolo(): string {
    const v = this.veicolo();
    return v ? `${v.marca} ${v.modello} ${v.targa ?? ''}`.trim() : 'Nuovo veicolo';
  }

  periodo(p: PeriodoProprieta): string {
    return p.al ? `dal ${dataIt(p.dal)} al ${dataIt(p.al)}` : `dal ${dataIt(p.dal)}, proprietario attuale`;
  }

  async salva(f: VeicoloInput): Promise<void> {
    const attuale = this.veicolo();
    this.esistente.set(null);
    await this.esegui(async () => {
      try {
        const salvato = await this.api.salva(f, attuale?.id);
        this.mostra(salvato);
        await this.avvisa('Veicolo salvato');
        if (!attuale) await this.router.navigate(['/gestione/veicoli', salvato.id], { replaceUrl: true });
      } catch (e) {
        this.esistente.set(veicoloEsistente(e));
        throw e;
      }
    });
  }

  nuovoPassaggio(): void {
    this.passaggio.set({ proprietario: null, dal: oggiIso() });
  }

  async registraPassaggio(): Promise<void> {
    const p = this.passaggio()!;
    if (!p.proprietario || !p.dal) {
      this.errore.set('Indica il nuovo proprietario e la data del passaggio');
      return;
    }
    await this.esegui(async () => {
      const aggiornato = await this.api.passaggio(this.veicolo()!.id, p.proprietario!.id, p.dal);
      this.veicolo.set(aggiornato);
      // Le modifiche non salvate del modulo restano: cambia solo il proprietario.
      const f = this.form();
      if (f) f.proprietarioId = aggiornato.proprietarioId;
      this.passaggio.set(null);
      await this.avvisa('Passaggio registrato');
    });
  }

  async elimina(): Promise<void> {
    const v = this.veicolo()!;
    if (!(await this.conferma(`Eliminare ${this.titolo()}, con lo storico dei proprietari?`))) return;
    await this.esegui(async () => {
      const disattivato = await this.api.elimina(v.id);
      await this.avvisa(disattivato ? 'Veicolo in uso: è stato disattivato' : 'Veicolo eliminato');
      await this.router.navigateByUrl('/gestione/veicoli');
    });
  }

  private mostra(v: Veicolo): void {
    this.veicolo.set(v);
    const { id: _id, proprietario: _nome, portataKg: _portata, storico: _storico, ...campi } = v;
    this.form.set(campi);
  }
}

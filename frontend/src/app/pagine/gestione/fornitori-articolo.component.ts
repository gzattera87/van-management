import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonInput, IonItem, IonLabel, IonList, IonText, IonToggle } from '@ionic/angular';

import { dataIt, euro, numero } from '../../core/formati';
import {
  SoggettiService,
  type FornitoreArticolo,
  type FornitoreArticoloInput,
  type Soggetto,
} from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { CreazioneRapidaSoggettoComponent } from '../../shared/creazione-rapida-soggetto.component';
import { Scheda } from '../../shared/scheda';

const vuoto = (): FornitoreArticoloInput => ({
  codiceFornitore: null,
  prezzo: null as unknown as number,
  giorniConsegna: null,
  preferito: false,
});

/** Codici, prezzi di acquisto e tempi di consegna dei fornitori di un articolo. */
@Component({
  selector: 'app-fornitori-articolo',
  imports: [
    FormsModule,
    RouterLink,
    IonList,
    IonItem,
    IonLabel,
    IonBadge,
    IonButton,
    IonInput,
    IonToggle,
    IonText,
    CampoRicercaComponent,
    CreazioneRapidaSoggettoComponent,
  ],
  template: `
    <h2>Fornitori</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-fornitori">{{ errore() }}</p></ion-text
      >
    }
    <ion-list>
      @for (x of fornitori(); track x.soggettoId) {
        <ion-item data-testid="fornitore">
          <ion-label class="ion-text-wrap">
            <h3>
              <a [routerLink]="['/gestione/soggetti', x.soggettoId]">{{ x.fornitore }}</a>
            </h3>
            <p>{{ dettagli(x) }}</p>
          </ion-label>
          @if (x.preferito) {
            <ion-badge data-testid="preferito">Preferito</ion-badge>
          }
          <ion-button fill="clear" (click)="modifica(x)">Modifica</ion-button>
          <ion-button fill="clear" color="danger" (click)="elimina(x)">Togli</ion-button>
        </ion-item>
      }
    </ion-list>

    @if (form(); as f) {
      @if (nuovoFornitore() !== null) {
        <app-creazione-rapida-soggetto
          [testo]="nuovoFornitore()!"
          (creato)="creato($event)"
          (annullato)="nuovoFornitore.set(null)"
        />
      } @else {
        <form (ngSubmit)="salva(f)">
          @if (scelto(); as s) {
            <p>
              <strong>{{ s.etichetta }}</strong>
              @if (!inModifica()) {
                <ion-button fill="clear" size="small" (click)="scelto.set(null)">Cambia</ion-button>
              }
            </p>
          } @else {
            <app-campo-ricerca
              etichetta="Fornitore"
              nuovo="+ Nuovo fornitore"
              [cerca]="cerca"
              (scelta)="scelto.set($event)"
              (nuovoRichiesto)="nuovoFornitore.set($event)"
              data-testid="campo-fornitore"
            />
          }
          <ion-list>
            <ion-item>
              <ion-input
                label="Codice del fornitore"
                labelPlacement="floating"
                name="codiceFornitore"
                maxlength="40"
                [(ngModel)]="f.codiceFornitore"
                data-testid="fornitore-codice"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Prezzo di acquisto (€)"
                labelPlacement="floating"
                name="prezzo"
                type="number"
                min="0"
                step="0.0001"
                inputmode="decimal"
                required
                [(ngModel)]="f.prezzo"
                data-testid="fornitore-prezzo"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Giorni di consegna"
                labelPlacement="floating"
                name="giorniConsegna"
                type="number"
                min="0"
                step="1"
                [(ngModel)]="f.giorniConsegna"
              />
            </ion-item>
            <ion-item>
              <ion-toggle name="preferito" [(ngModel)]="f.preferito" data-testid="fornitore-preferito"
                >Fornitore preferito</ion-toggle
              >
            </ion-item>
          </ion-list>
          <ion-button type="submit" [disabled]="inCorso() || !scelto()" data-testid="fornitore-salva"
            >Salva fornitore</ion-button
          >
          <ion-button fill="clear" (click)="form.set(null)">Annulla</ion-button>
        </form>
      }
    } @else {
      <ion-button fill="outline" (click)="nuovo()" data-testid="fornitore-nuovo">Aggiungi fornitore</ion-button>
    }
  `,
})
export class FornitoriArticoloComponent extends Scheda implements OnInit {
  private readonly api = inject(SoggettiService);

  readonly articoloId = input.required<number>();
  /** Costo attuale dell'articolo, per proporne l'aggiornamento. */
  readonly costo = input<number | null>(null);
  /** L'utente ha accettato di aggiornare il costo dell'articolo. */
  readonly nuovoCosto = output<number>();

  readonly fornitori = signal<FornitoreArticolo[]>([]);
  readonly form = signal<FornitoreArticoloInput | null>(null);
  readonly scelto = signal<Voce | null>(null);
  readonly inModifica = signal(false);
  readonly nuovoFornitore = signal<string | null>(null);

  readonly cerca = async (q: string): Promise<Voce[]> =>
    (await this.api.cercaFornitori(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => this.fornitori.set(await this.api.fornitori(this.articoloId())));
  }

  dettagli(x: FornitoreArticolo): string {
    return [
      x.codiceFornitore && `codice ${x.codiceFornitore}`,
      euro(x.prezzo),
      x.giorniConsegna !== null && `consegna in ${x.giorniConsegna} giorni`,
      `aggiornato il ${dataIt(x.aggiornatoIl)}`,
    ]
      .filter(Boolean)
      .join(' · ');
  }

  nuovo(): void {
    this.inModifica.set(false);
    this.scelto.set(null);
    this.nuovoFornitore.set(null);
    this.form.set({ ...vuoto(), preferito: !this.fornitori().length });
  }

  modifica(x: FornitoreArticolo): void {
    const { soggettoId, fornitore, aggiornatoIl: _data, ...campi } = x;
    this.inModifica.set(true);
    this.nuovoFornitore.set(null);
    this.scelto.set({ id: soggettoId, etichetta: fornitore });
    this.form.set(campi);
  }

  creato(s: Soggetto): void {
    this.scelto.set({ id: s.id, etichetta: s.nomeCompleto });
    this.nuovoFornitore.set(null);
  }

  async salva(f: FornitoreArticoloInput): Promise<void> {
    const fornitore = this.scelto();
    if (!fornitore) return;
    const prezzo = numero(f.prezzo);
    const riuscito = await this.esegui(async () => {
      this.fornitori.set(
        await this.api.salvaFornitore(this.articoloId(), fornitore.id, {
          ...f,
          prezzo: prezzo as number,
          giorniConsegna: numero(f.giorniConsegna),
        }),
      );
      this.form.set(null);
    });
    // Il costo non cambia da solo: lo si propone quando il prezzo del preferito è diverso.
    if (riuscito && f.preferito && prezzo !== null && prezzo !== this.costo()) {
      if (await this.conferma(`Aggiornare il costo dell'articolo a ${euro(prezzo)}?`, 'Aggiorna costo'))
        this.nuovoCosto.emit(prezzo);
    }
  }

  async elimina(x: FornitoreArticolo): Promise<void> {
    if (!(await this.conferma(`Togliere il fornitore ${x.fornitore}?`, 'Togli'))) return;
    await this.esegui(async () => {
      await this.api.eliminaFornitore(this.articoloId(), x.soggettoId);
      this.fornitori.update((v) => v.filter((f) => f.soggettoId !== x.soggettoId));
    });
  }
}

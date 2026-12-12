import { Component, computed, inject, input, linkedSignal, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { addIcons } from 'ionicons';
import { add, remove } from 'ionicons/icons';
import {
  AlertController, IonButton, IonChip, IonIcon, IonInput, IonItem, IonLabel, IonList, IonNote, IonSelect, IonSelectOption, IonText,
  IonToggle,
} from '@ionic/angular';
import { AdminAssenzeService, AssenzeService, COLORI_ASSENZA, descriviAssenza } from '../../core/assenze.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno } from '../../core/formati';
import { Assenza, AssenzaInput, TIPI_ASSENZA, TipoAssenza } from '../../core/modelli';
import { PersonaScelta } from '../../core/persone.service';

/** Quanto restituisce il server: le assenze create, quella modificata, niente dopo l'eliminazione. */
type DatoEsito = Assenza[] | Assenza | void;
export interface EsitoAssenza { ruolo: 'salvato' | 'eliminato'; dato: DatoEsito }

/**
 * Modulo di un'assenza propria: tipo, giornata intera o ore, nota. In creazione si può indicare "fino al" per registrare
 * più giorni (il server salta fine settimana e festivi). Lo usano la finestra di modifica e la schermata di aggiunta:
 * "Salva" è di chi lo ospita, che riceve l'`esito`.
 *
 * Con `dipendenteId` l'Amministratore registra per un'altra persona (API amministrative); con `persone` il modulo mostra il
 * campo "Persona" in creazione, altrimenti la persona la sceglie chi lo ospita (scheda "Ferie o permessi").
 */
@Component({
  selector: 'app-modulo-assenza',
  imports: [
    FormsModule, IonButton, IonList, IonItem, IonLabel, IonInput, IonToggle, IonChip, IonIcon, IonNote, IonText, IonSelect,
    IonSelectOption,
  ],
  styles: `
    :host { display: block; }
    .tipi { display: flex; flex-wrap: wrap; gap: 4px; padding: 8px 12px; }
    ion-chip.scelto { color: #fff; font-weight: 600; }
    .stepper { display: flex; align-items: center; justify-content: center; gap: 16px; width: 100%; padding: 8px 0; }
    .stepper strong { font-size: 1.4rem; min-width: 90px; text-align: center; }
  `,
  template: `
    <ion-list lines="full">
      <ion-item lines="none"><ion-label><h2 data-testid="giorno-assenza">{{ etichetta() }}</h2></ion-label></ion-item>
      @if (persone().length && !dato()) {
        <ion-item>
          <ion-select label="Persona" interface="popover" [value]="selezionata()" (ionChange)="scegli($event.detail.value)"
            data-testid="campo-persona-assenza">
            @for (p of persone(); track p.id) { <ion-select-option [value]="p.id">{{ p.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
      } @else if (dato() && perConto()) {
        <ion-item lines="none"><ion-label>Persona: <span data-testid="persona-assenza">{{ dato()!.dipendenteNome }}</span></ion-label></ion-item>
      }
      <div class="tipi" role="radiogroup" aria-label="Tipo di assenza">
        @for (t of tipi; track t) {
          <ion-chip [outline]="tipo() !== t" [class.scelto]="tipo() === t" [style.--background]="tipo() === t ? colori[t] : null"
            [style.border-color]="colori[t]" (click)="tipo.set(t)" role="radio" [attr.aria-checked]="tipo() === t"
            [attr.data-testid]="'tipo-' + t">{{ t }}</ion-chip>
        }
      </div>
      <ion-item>
        <ion-toggle [ngModel]="giornataIntera()" (ngModelChange)="giornataIntera.set($event)" data-testid="campo-giornata-intera">
          Giornata intera
        </ion-toggle>
      </ion-item>
      @if (giornataIntera()) {
        @if (!dato()) {
          <ion-item>
            <ion-input label="Fino al (facoltativo)" labelPlacement="stacked" type="date" [min]="giorno()" [(ngModel)]="al"
              helperText="Per più giorni: fine settimana e festivi esclusi" data-testid="campo-al" />
          </ion-item>
        }
      } @else {
        <ion-item>
          <div class="stepper">
            <ion-button fill="outline" (click)="cambia(-1)" [disabled]="minuti() <= passo()" aria-label="Meno" data-testid="meno"><ion-icon slot="icon-only" name="remove" /></ion-button>
            <strong data-testid="durata-assenza">{{ durata(minuti()) }}</strong>
            <ion-button fill="outline" (click)="cambia(1)" [disabled]="minuti() >= 16 * 60" aria-label="Più" data-testid="piu"><ion-icon slot="icon-only" name="add" /></ion-button>
          </div>
        </ion-item>
      }
      <ion-item>
        <ion-input label="Nota (facoltativa)" labelPlacement="floating" maxlength="300" [(ngModel)]="note" data-testid="campo-note" />
      </ion-item>
    </ion-list>
    @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }
    @if (dato(); as d) {
      <div class="ion-padding">
        <ion-note>{{ descrivi(d) }}</ion-note>
        <ion-button expand="block" fill="outline" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina-assenza">Elimina</ion-button>
      </div>
    }`,
})
export class ModuloAssenza implements OnInit {
  private readonly alert = inject(AlertController);
  private readonly api = inject(AssenzeService);
  private readonly apiAdmin = inject(AdminAssenzeService);

  /** Giorno della nuova assenza; in modifica vale quello di `dato`. */
  readonly data = input('');
  readonly dato = input<Assenza>();
  /** Passo delle durate in minuti. */
  readonly passo = input(15);
  /** Persona dell'assenza se non è chi la registra (solo Amministratore); null/assente = la propria. */
  readonly dipendenteId = input<number | null>(null);
  /** Persone tra cui scegliere in creazione; vuoto = nessun campo "Persona" nel modulo. */
  readonly persone = input<PersonaScelta[]>([]);
  /** Id di chi registra: nel campo "Persona" rappresenta "me stesso". */
  readonly proprioId = input<number | null>(null);
  readonly esito = output<EsitoAssenza>();
  /** Persona scelta (segue `dipendenteId` quando cambia dall'esterno); null = la propria. */
  private readonly scelta = linkedSignal(() => this.dipendenteId());
  readonly perConto = computed(() => this.scelta() !== null);
  readonly selezionata = computed(() => this.scelta() ?? this.proprioId());
  readonly giorno = computed(() => this.dato()?.data ?? this.data());

  readonly tipi = TIPI_ASSENZA;
  readonly colori = COLORI_ASSENZA;
  readonly durata = durata;
  readonly descrivi = descriviAssenza;
  readonly tipo = signal<TipoAssenza>('Ferie');
  readonly giornataIntera = signal(true);
  readonly minuti = signal(120);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  al = '';
  note = '';

  constructor() {
    addIcons({ add, remove });
  }

  ngOnInit() {
    const d = this.dato();
    if (!d) return;
    this.tipo.set(d.tipo);
    this.giornataIntera.set(d.giornataIntera);
    if (d.minuti) this.minuti.set(d.minuti);
    this.note = d.note ?? '';
  }

  scegli(id: number) { this.scelta.set(id === this.proprioId() ? null : id); }

  etichetta() { return this.giorno() ? etichettaGiorno(this.giorno()) : ''; }

  cambia(verso: 1 | -1) {
    this.minuti.update((m) => Math.min(16 * 60, Math.max(this.passo(), m + verso * this.passo())));
  }

  richiesta(): AssenzaInput {
    const intera = this.giornataIntera();
    const dal = this.giorno();
    return {
      dal,
      al: intera && !this.dato() && this.al && this.al > dal ? this.al : null,
      tipo: this.tipo(),
      giornataIntera: intera,
      minuti: intera ? null : this.minuti(),
      note: this.note.trim() || null,
    };
  }

  salva() {
    const x = this.richiesta();
    const d = this.dato();
    const persona = this.scelta();
    return this.esegui(() => {
      if (!persona) return d ? this.api.modifica(d.id, x) : this.api.crea(x);
      // Per conto di altri: in creazione indica la persona, in modifica la persona resta quella dell'assenza.
      return d ? this.apiAdmin.modifica(d.id, x) : this.apiAdmin.crea({ ...x, dipendenteId: persona });
    }, 'salvato');
  }

  async elimina() {
    const d = this.dato();
    if (!d) return;
    const a = await this.alert.create({
      header: 'Eliminare l\'assenza?',
      message: descriviAssenza(d),
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Elimina', role: 'destructive' }],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    await this.esegui(() => (this.scelta() ? this.apiAdmin : this.api).elimina(d.id), 'eliminato');
  }

  private async esegui(azione: () => Promise<DatoEsito>, ruolo: EsitoAssenza['ruolo']) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const dato = await azione();
      this.esito.emit({ ruolo, dato });
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

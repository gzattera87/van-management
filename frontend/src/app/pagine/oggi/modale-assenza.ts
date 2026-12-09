import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { addIcons } from 'ionicons';
import { add, remove } from 'ionicons/icons';
import {
  AlertController, IonButton, IonButtons, IonChip, IonContent, IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList,
  IonNote, IonText, IonTitle, IonToggle, IonToolbar, ModalController,
} from '@ionic/angular';
import { AssenzeService, COLORI_ASSENZA, descriviAssenza } from '../../core/assenze.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno } from '../../core/formati';
import { Assenza, AssenzaInput, TIPI_ASSENZA, TipoAssenza } from '../../core/modelli';

/**
 * Modulo di un'assenza propria: tipo, giornata intera o ore, nota. In creazione si può indicare "fino al" per registrare
 * più giorni (il server salta fine settimana e festivi). Si chiude con `salvato` o `eliminato`.
 */
@Component({
  selector: 'app-modale-assenza',
  imports: [
    FormsModule, IonHeader, IonToolbar, IonTitle, IonButtons, IonButton, IonContent, IonList, IonItem, IonLabel, IonInput,
    IonToggle, IonChip, IonIcon, IonNote, IonText,
  ],
  styles: `
    .tipi { display: flex; flex-wrap: wrap; gap: 4px; padding: 8px 12px; }
    ion-chip.scelto { color: #fff; font-weight: 600; }
    .stepper { display: flex; align-items: center; justify-content: center; gap: 16px; width: 100%; padding: 8px 0; }
    .stepper strong { font-size: 1.4rem; min-width: 90px; text-align: center; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="annulla()">Annulla</ion-button></ion-buttons>
        <ion-title>{{ dato ? 'Assenza' : 'Nuova assenza' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="salva()" [disabled]="inCorso()" data-testid="salva-assenza">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <ion-list lines="full">
        <ion-item lines="none"><ion-label><h2 data-testid="giorno-assenza">{{ etichetta() }}</h2></ion-label></ion-item>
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
          @if (!dato) {
            <ion-item>
              <ion-input label="Fino al (facoltativo)" labelPlacement="stacked" type="date" [min]="data" [(ngModel)]="al"
                helperText="Per più giorni: fine settimana e festivi esclusi" data-testid="campo-al" />
            </ion-item>
          }
        } @else {
          <ion-item>
            <div class="stepper">
              <ion-button fill="outline" (click)="cambia(-1)" [disabled]="minuti() <= passo" aria-label="Meno" data-testid="meno"><ion-icon slot="icon-only" name="remove" /></ion-button>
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
      @if (dato) {
        <div class="ion-padding">
          <ion-note>{{ descrivi(dato) }}</ion-note>
          <ion-button expand="block" fill="outline" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina-assenza">Elimina</ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleAssenza implements OnInit {
  private readonly modal = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly api = inject(AssenzeService);

  /** Impostati da ModalController (componentProps): giorno, assenza da modificare, passo delle durate. */
  data = '';
  dato?: Assenza;
  passo = 15;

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
    const d = this.dato;
    if (!d) return;
    this.data = d.data;
    this.tipo.set(d.tipo);
    this.giornataIntera.set(d.giornataIntera);
    if (d.minuti) this.minuti.set(d.minuti);
    this.note = d.note ?? '';
  }

  etichetta() { return this.data ? etichettaGiorno(this.data) : ''; }

  cambia(verso: 1 | -1) {
    this.minuti.update((m) => Math.min(16 * 60, Math.max(this.passo, m + verso * this.passo)));
  }

  annulla() { return this.modal.dismiss(undefined, 'annulla'); }

  richiesta(): AssenzaInput {
    const intera = this.giornataIntera();
    return {
      dal: this.data,
      al: intera && !this.dato && this.al && this.al > this.data ? this.al : null,
      tipo: this.tipo(),
      giornataIntera: intera,
      minuti: intera ? null : this.minuti(),
      note: this.note.trim() || null,
    };
  }

  salva() {
    const x = this.richiesta();
    return this.esegui(() => (this.dato ? this.api.modifica(this.dato.id, x) : this.api.crea(x)), 'salvato');
  }

  async elimina() {
    if (!this.dato) return;
    const a = await this.alert.create({
      header: 'Eliminare l\'assenza?',
      message: descriviAssenza(this.dato),
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Elimina', role: 'destructive' }],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    const id = this.dato.id;
    await this.esegui(() => this.api.elimina(id), 'eliminato');
  }

  private async esegui(azione: () => Promise<unknown>, esito: 'salvato' | 'eliminato') {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const r = await azione();
      await this.modal.dismiss(r, esito);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

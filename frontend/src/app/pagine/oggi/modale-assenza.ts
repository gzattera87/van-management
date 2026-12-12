import { Component, inject } from '@angular/core';
import { IonButton, IonButtons, IonContent, IonHeader, IonTitle, IonToolbar, ModalController } from '@ionic/angular';
import { Assenza } from '../../core/modelli';
import { PersonaScelta } from '../../core/persone.service';
import { EsitoAssenza, ModuloAssenza } from './modulo-assenza';

/** Finestra di modifica di un'assenza propria. Si chiude con `salvato` o `eliminato`. */
@Component({
  selector: 'app-modale-assenza',
  imports: [IonHeader, IonToolbar, IonTitle, IonButtons, IonButton, IonContent, ModuloAssenza],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="annulla()">Annulla</ion-button></ion-buttons>
        <ion-title>{{ dato ? 'Assenza' : 'Nuova assenza' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="modulo.salva()" [disabled]="modulo.inCorso()" data-testid="salva-assenza">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <app-modulo-assenza #modulo [data]="data" [dato]="dato" [passo]="passo" [dipendenteId]="dipendenteId" [persone]="persone" [proprioId]="proprioId" (esito)="chiudi($event)" />
    </ion-content>`,
})
export class ModaleAssenza {
  private readonly modal = inject(ModalController);

  /** Impostati da ModalController (componentProps): giorno, assenza da modificare, passo delle durate. */
  data = '';
  dato?: Assenza;
  passo = 15;
  /** Solo Amministratore: persona dell'assenza (null = la propria), persone tra cui scegliere in creazione, id proprio. */
  dipendenteId: number | null = null;
  persone: PersonaScelta[] = [];
  proprioId: number | null = null;

  annulla() { return this.modal.dismiss(undefined, 'annulla'); }

  chiudi(e: EsitoAssenza) { return this.modal.dismiss(e.dato, e.ruolo); }
}

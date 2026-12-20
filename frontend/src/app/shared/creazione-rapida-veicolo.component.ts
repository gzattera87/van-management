import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonInput, IonItem, IonList, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../core/errori';
import { VeicoliService, veicoloEsistente, veicoloVuoto, type Veicolo } from '../core/veicoli.service';

/**
 * Nuovo veicolo senza lasciare la pagina, con il proprietario già proposto: identificativi e modello; il resto si
 * completa poi dalla scheda.
 */
@Component({
  selector: 'app-creazione-rapida-veicolo',
  imports: [FormsModule, RouterLink, IonList, IonItem, IonInput, IonButton, IonText],
  template: `
    <form (ngSubmit)="crea()" data-testid="creazione-rapida-veicolo">
      <h3>Nuovo veicolo di {{ proprietario() }}</h3>
      <ion-list>
        <ion-item>
          <ion-input
            label="Targa"
            labelPlacement="floating"
            name="targa"
            maxlength="15"
            [(ngModel)]="form.targa"
            data-testid="rapida-targa"
          />
        </ion-item>
        <ion-item>
          <ion-input label="Telaio" labelPlacement="floating" name="telaio" maxlength="20" [(ngModel)]="form.telaio" />
        </ion-item>
        <ion-item>
          <ion-input
            label="Marca"
            labelPlacement="floating"
            name="marca"
            maxlength="60"
            [(ngModel)]="form.marca"
            data-testid="rapida-marca"
          />
        </ion-item>
        <ion-item>
          <ion-input
            label="Modello"
            labelPlacement="floating"
            name="modello"
            maxlength="60"
            [(ngModel)]="form.modello"
            data-testid="rapida-modello"
          />
        </ion-item>
        <ion-item>
          <ion-input
            label="Allestimento di base"
            labelPlacement="floating"
            name="versione"
            maxlength="60"
            [(ngModel)]="form.versione"
          />
        </ion-item>
      </ion-list>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert">{{ errore() }}</p></ion-text
        >
      }
      @if (esistente(); as id) {
        <ion-button size="small" fill="outline" [routerLink]="['/gestione/veicoli', id]">
          Apri il veicolo esistente
        </ion-button>
      }
      <ion-button type="submit" [disabled]="inCorso()" data-testid="rapida-veicolo-salva">Crea</ion-button>
      <ion-button fill="clear" (click)="annullato.emit()">Annulla</ion-button>
    </form>
  `,
})
export class CreazioneRapidaVeicoloComponent {
  private readonly api = inject(VeicoliService);

  readonly proprietarioId = input.required<number>();
  readonly proprietario = input.required<string>();
  readonly creato = output<Veicolo>();
  readonly annullato = output<void>();

  readonly form = veicoloVuoto();
  readonly errore = signal('');
  readonly esistente = signal<number | null>(null);
  readonly inCorso = signal(false);

  async crea(): Promise<void> {
    this.errore.set('');
    this.esistente.set(null);
    this.inCorso.set(true);
    try {
      this.creato.emit(await this.api.salva({ ...this.form, proprietarioId: this.proprietarioId() }));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      this.esistente.set(veicoloEsistente(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

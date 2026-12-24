import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonInput, IonItem, IonLabel, IonList, IonListHeader, IonText } from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import { euro } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import { StipendiService, type CostoEffettivo } from '../../core/stipendi.service';

/** Scheda del dipendente: costo orario effettivo dagli stipendi, confrontato con quello in uso. */
@Component({
  selector: 'app-costo-effettivo',
  imports: [FormsModule, IonList, IonListHeader, IonItem, IonLabel, IonInput, IonButton, IonText],
  template: `
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    @if (dati(); as d) {
      <ion-list lines="full" class="ion-margin-top" data-testid="costo-effettivo">
        <ion-list-header>Costo orario effettivo</ion-list-header>
        @if (d.costoOrario !== null) {
          <ion-item>
            <ion-label class="ion-text-wrap">
              <h2 data-testid="effettivo">{{ euro(d.costoOrario) }}/h</h2>
              <p>
                {{ euro(d.costoAzienda) }} di costo azienda su {{ ore(d.minuti) }}, in {{ d.mesi }} mesi chiusi. In uso:
                {{ d.costoInUso === null ? 'nessun costo' : euro(d.costoInUso) + '/h' }}.
              </p>
              @if (d.mesi < 12) {
                <p data-testid="periodo-breve">
                  Meno di 12 mesi: tredicesima e altre mensilità pesano in modo non proporzionato, il valore è
                  indicativo.
                </p>
              }
            </ion-label>
          </ion-item>
          <ion-item>
            <ion-input label="Dal" labelPlacement="stacked" type="date" [(ngModel)]="dal" data-testid="effettivo-dal" />
            <ion-button
              slot="end"
              fill="outline"
              [disabled]="inCorso() || !dal"
              (click)="usa(d.costoOrario)"
              data-testid="usa-costo"
            >
              Usa questo costo
            </ion-button>
          </ion-item>
        } @else {
          <ion-item>
            <ion-label class="ion-text-wrap" data-testid="dati-insufficienti">
              @if (d.mesi < 3) {
                I dati non bastano: servono almeno 3 mesi chiusi con il costo azienda di tutti i compensi (ora
                {{ d.mesi }}).
              } @else {
                I dati non bastano: nei mesi considerati non ci sono ore registrate.
              }
            </ion-label>
          </ion-item>
        }
      </ion-list>
    }
  `,
})
export class CostoEffettivoComponent implements OnInit {
  private readonly api = inject(StipendiService);
  private readonly anagrafiche = inject(AnagraficheService);

  readonly dipendenteId = input.required<number>();
  /** È nata una nuova decorrenza: la scheda ricarica lo storico. */
  readonly usato = output<void>();

  readonly dati = signal<CostoEffettivo | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly euro = euro;
  readonly ore = formatoMinuti;
  dal = '';

  ngOnInit(): void {
    void this.carica();
  }

  async carica(): Promise<void> {
    try {
      const d = await this.api.costoEffettivo(this.dipendenteId());
      this.dal ||= d.propostaDal;
      this.dati.set(d);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async usa(costoOrario: number): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.anagrafiche.aggiungiCosto(this.dipendenteId(), { dal: this.dal, costoOrario });
      await this.carica();
      this.usato.emit();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

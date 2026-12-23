import { Component, OnInit, effect, inject, untracked } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { calendarOutline, hammerOutline, timeOutline } from 'ionicons/icons';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CodaService } from '../../core/coda.service';
import { ConnessioneService } from '../../core/connessione.service';
import { MaterialiService } from '../../core/materiali.service';
import { SincronizzazioneService } from '../../core/sincronizzazione.service';
import { BarraStatoComponent } from '../../shared/barra-stato.component';

/** Area Officina: schede in basso (Oggi, Lavori, Storico) e barra di stato della rete e della coda. */
@Component({
  selector: 'app-officina',
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel, BarraStatoComponent],
  template: `
    <app-barra-stato />
    <ion-tabs>
      <ion-tab-bar slot="bottom">
        <ion-tab-button tab="oggi" data-testid="scheda-oggi">
          <ion-icon name="time-outline" /><ion-label>Oggi</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="lavori" data-testid="scheda-lavori">
          <ion-icon name="hammer-outline" /><ion-label>Lavori</ion-label>
        </ion-tab-button>
        <ion-tab-button tab="storico" data-testid="scheda-storico">
          <ion-icon name="calendar-outline" /><ion-label>Storico</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class OfficinaPage implements OnInit {
  private readonly sync = inject(SincronizzazioneService);
  private readonly coda = inject(CodaService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly connessione = inject(ConnessioneService);
  private readonly materiali = inject(MaterialiService);

  constructor() {
    addIcons({ calendarOutline, hammerOutline, timeOutline });
    // Lavori, materiali e articoli si scaricano in anticipo: in officina la rete può mancare.
    effect(() => {
      if (this.azienda.aziendaId() === null || !this.connessione.online()) return;
      untracked(() => void this.materiali.scarica());
    });
  }

  ngOnInit(): void {
    // Da qui in poi cataloghi, ore e coda seguono la rete e l'azienda.
    this.sync.avvia();
    void this.coda.ricarica();
  }
}

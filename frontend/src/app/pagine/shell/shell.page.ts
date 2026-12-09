import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { addIcons } from 'ionicons';
import {
  businessOutline, calendarOutline, constructOutline, leafOutline, logOutOutline,
  settingsOutline, timeOutline,
} from 'ionicons/icons';
import {
  IonButtons, IonContent, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonMenu,
  IonMenuButton, IonSelect, IonSelectOption, IonTabBar, IonTabButton, IonTabs, IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { AuthService } from '../../core/auth.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { SessioneService } from '../../core/sessione.service';

interface Scheda { tab: string; etichetta: string; icona: string }

/** Shell a schede: le schede dipendono dal ruolo nell'azienda corrente. */
@Component({
  selector: 'app-shell',
  // ion-tabs è assoluto sull'intera pagina: lo si mette nel flusso, sotto l'intestazione, così le schede non finiscono coperte.
  styles: `ion-tabs { position: relative; flex: 1 1 auto; }`,
  imports: [
    RouterLink, IonMenu, IonHeader, IonToolbar, IonTitle, IonContent, IonList, IonItem, IonLabel,
    IonButtons, IonMenuButton, IonSelect, IonSelectOption, IonTabs, IonTabBar, IonTabButton, IonIcon,
  ],
  template: `
    <ion-menu contentId="principale">
      <ion-header><ion-toolbar><ion-title>Menu</ion-title></ion-toolbar></ion-header>
      <ion-content>
        <ion-list>
          @if (sessione.gestore()) {
            <ion-item button routerLink="/piattaforma" data-testid="menu-piattaforma"><ion-label>Piattaforma</ion-label></ion-item>
          }
          <ion-item button (click)="esci()" data-testid="menu-esci"><ion-label>Esci</ion-label></ion-item>
        </ion-list>
      </ion-content>
    </ion-menu>

    <div class="ion-page" id="principale">
      <ion-header>
        <ion-toolbar color="primary">
          <ion-buttons slot="start"><ion-menu-button /></ion-buttons>
          @if (azienda.piuAziende()) {
            <ion-select slot="end" aria-label="Azienda" interface="popover" data-testid="selettore-azienda"
              [value]="azienda.aziendaId()" (ionChange)="cambia($event.detail.value)">
              @for (a of azienda.aziende(); track a.id) {
                <ion-select-option [value]="a.id">{{ a.ragioneSociale }}</ion-select-option>
              }
            </ion-select>
          } @else {
            <ion-title data-testid="nome-azienda">{{ azienda.corrente()?.ragioneSociale ?? 'Rapportini' }}</ion-title>
          }
        </ion-toolbar>
      </ion-header>
      <ion-tabs>
        <ion-tab-bar slot="bottom">
          @for (s of schede(); track s.tab) {
            <ion-tab-button [tab]="s.tab" [attr.data-testid]="'scheda-' + s.tab">
              <ion-icon [name]="s.icona" /><ion-label>{{ s.etichetta }}</ion-label>
            </ion-tab-button>
          }
        </ion-tab-bar>
      </ion-tabs>
    </div>`,
})
export class ShellPage {
  readonly azienda = inject(AziendaCorrenteService);
  readonly sessione = inject(SessioneService);
  private readonly auth = inject(AuthService);
  private readonly cataloghi = inject(CataloghiService);
  private readonly clienti = inject(ClientiService);
  private readonly router = inject(Router);

  readonly schede = computed<Scheda[]>(() => {
    const corrente = this.azienda.corrente();
    if (!corrente) return [];
    const elenco: Scheda[] = [];
    if (corrente.registraOre) elenco.push({ tab: 'oggi', etichetta: 'Oggi', icona: 'leaf-outline' });
    elenco.push({ tab: 'storico', etichetta: 'Storico', icona: 'time-outline' });
    if (corrente.ruolo === 'Amministratore') {
      elenco.push(
        { tab: 'mese', etichetta: 'Mese', icona: 'calendar-outline' },
        { tab: 'anagrafiche', etichetta: 'Anagrafiche', icona: 'construct-outline' },
        { tab: 'impostazioni', etichetta: 'Impostazioni', icona: 'settings-outline' },
      );
    }
    return elenco;
  });

  constructor() {
    addIcons({ leafOutline, timeOutline, calendarOutline, constructOutline, settingsOutline, businessOutline, logOutOutline });
  }

  async cambia(id: number) {
    if (id === this.azienda.aziendaId()) return;
    await this.azienda.imposta(id);
    // Si riparte dalla scheda iniziale: le pagine si ricaricano con ruolo e dati della nuova azienda.
    await this.router.navigateByUrl('/' + this.azienda.tabIniziale(), { replaceUrl: true });
  }

  async esci() {
    await this.auth.esci();
    this.sessione.svuota();
    this.cataloghi.svuota();
    this.clienti.svuota();
    await this.azienda.imposta(null);
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }
}

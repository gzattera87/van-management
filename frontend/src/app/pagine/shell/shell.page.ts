import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { addIcons } from 'ionicons';
import {
  businessOutline, calendarNumberOutline, cloudOfflineOutline, cloudUploadOutline, gridOutline, leafOutline,
  logOutOutline, settingsOutline, timeOutline,
} from 'ionicons/icons';
import {
  AlertController, IonButton, IonButtons, IonContent, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonMenu,
  IonListHeader, IonMenuButton, IonNote, IonSelect, MenuController, ModalController, IonSelectOption, IonTabBar, IonTabButton, IonTabs,
  IonTitle, IonToggle, IonToolbar, ToastController,
} from '@ionic/angular';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CodaService } from '../../core/coda.service';
import { ConnessioneService } from '../../core/connessione.service';
import { giornoEOra } from '../../core/formati';
import { NotificheService } from '../../core/notifiche.service';
import { SbloccoService } from '../../core/sblocco.service';
import { SessioneService } from '../../core/sessione.service';
import { SincronizzazioneService } from '../../core/sincronizzazione.service';
import { UscitaService, avvisoNonInviati } from '../../core/uscita.service';
import { AREE_GESTIONE } from '../gestione/aree';
import { LogoAziendaComponent } from './logo-azienda.component';
import { ModaleCalendario } from './modale-calendario';

interface Scheda { tab: string; etichetta: string; icona: string }

/**
 * Shell a schede: le schede dipendono dal ruolo nell'azienda corrente. Sotto l'intestazione, la barra di stato
 * mostra l'assenza di rete con l'età dei dati e gli interventi in coda con "Invia ora".
 */
@Component({
  selector: 'app-shell',
  // ion-tabs è assoluto sull'intera pagina: lo si mette nel flusso, sotto l'intestazione, così le schede non finiscono coperte.
  styles: `
    ion-tabs { position: relative; flex: 1 1 auto; }
    /* In stile iOS il titolo è centrato sopra tutta la barra: un logo largo lo coprirebbe. */
    ion-title.ios { position: static; padding-inline: 8px; text-align: start; }
    app-logo-azienda { margin-inline-end: 4px; }
    .barra-stato {
      display: flex; align-items: center; gap: 8px; flex-wrap: wrap; padding: 4px 12px; font-size: 0.85rem;
      background: var(--ion-color-light); color: var(--ion-color-dark);
    }
    .barra-stato.offline { background: var(--ion-color-medium); color: var(--ion-color-medium-contrast); }
    .barra-stato ion-icon { vertical-align: -2px; }
    .barra-stato ion-button { margin: 0 0 0 auto; height: 28px; }
  `,
  imports: [
    RouterLink, IonMenu, IonHeader, IonToolbar, IonTitle, IonContent, IonList, IonItem, IonLabel, IonButton,
    IonButtons, IonMenuButton, IonSelect, IonSelectOption, IonTabs, IonTabBar, IonTabButton, IonIcon, IonListHeader,
    IonToggle, IonNote, LogoAziendaComponent,
  ],
  template: `
    <ion-menu contentId="principale" (ionWillOpen)="caricaPreferenze()">
      <ion-header><ion-toolbar><ion-title>Menu</ion-title></ion-toolbar></ion-header>
      <ion-content>
        <ion-list>
          @if (sessione.gestore()) {
            <ion-item button routerLink="/piattaforma" data-testid="menu-piattaforma"><ion-label>Piattaforma</ion-label></ion-item>
          }
          @if (azienda.registraOre()) {
            <ion-item button (click)="collegaCalendario()" data-testid="menu-calendario"><ion-label>Collega al calendario</ion-label></ion-item>
          }
          <ion-item button (click)="esci()" data-testid="menu-esci"><ion-label>Esci</ion-label></ion-item>
          @if (sblocco.disponibile()) {
            <ion-item>
              <ion-toggle [checked]="sblocco.attivo()" (ionChange)="impostaSblocco($event)" data-testid="menu-sblocco">
                Sblocco con impronta o volto
              </ion-toggle>
            </ion-item>
          }
        </ion-list>
        @if (azienda.registraOre() || notifiche.stato() !== 'non-supportate') {
          <ion-list data-testid="menu-promemoria">
            <ion-list-header>Promemoria</ion-list-header>
            @if (azienda.registraOre() && promemoriaAttivi() !== null) {
              <ion-item>
                <ion-toggle [checked]="promemoriaAttivi()" (ionChange)="impostaPromemoria($event.detail.checked)"
                  data-testid="interruttore-promemoria">Promemoria giornaliero</ion-toggle>
              </ion-item>
            }
            @switch (notifiche.stato()) {
              @case ('attive') {
                <ion-item lines="none" data-testid="notifiche-attive">
                  <ion-label color="success">Promemoria attivi su questo dispositivo</ion-label>
                </ion-item>
                <ion-item button (click)="notifiche.rimuoviDispositivo()" data-testid="notifiche-disattiva">
                  <ion-label>Disattiva su questo dispositivo</ion-label>
                </ion-item>
              }
              @case ('disattive') {
                <ion-item button (click)="attivaNotifiche()" data-testid="notifiche-attiva-menu">
                  <ion-label>Attiva le notifiche su questo dispositivo</ion-label>
                </ion-item>
              }
              @case ('bloccate') {
                <ion-item lines="none"><ion-note>Notifiche bloccate: riattivale dalle impostazioni del browser</ion-note></ion-item>
              }
              @case ('da-installare') {
                <ion-item button (click)="notifiche.guidaIos()" data-testid="notifiche-guida-ios">
                  <ion-label>Come ricevere i promemoria su iPhone</ion-label>
                </ion-item>
              }
            }
          </ion-list>
        }
      </ion-content>
    </ion-menu>

    <div class="ion-page" id="principale">
      <ion-header>
        <ion-toolbar color="primary">
          <ion-buttons slot="start"><ion-menu-button /></ion-buttons>
          <app-logo-azienda slot="start" [aziendaId]="azienda.aziendaId()" [versione]="azienda.corrente()?.logoVersione ?? null"
            [nome]="azienda.corrente()?.ragioneSociale ?? 'green-sheets'" />
          @if (azienda.piuAziende()) {
            <ion-select slot="end" aria-label="Azienda" interface="popover" data-testid="selettore-azienda"
              [value]="azienda.aziendaId()" (ionChange)="cambia($event.detail.value)">
              @for (a of azienda.aziende(); track a.id) {
                <ion-select-option [value]="a.id">{{ a.ragioneSociale }}</ion-select-option>
              }
            </ion-select>
          } @else {
            <ion-title data-testid="nome-azienda">{{ azienda.corrente()?.ragioneSociale ?? 'green-sheets' }}</ion-title>
          }
        </ion-toolbar>
      </ion-header>
      @if (!connessione.online() || coda.totale()) {
        <div class="barra-stato" [class.offline]="!connessione.online()" data-testid="barra-stato">
          @if (!connessione.online()) {
            <span data-testid="barra-offline"><ion-icon name="cloud-offline-outline" /> {{ testoOffline() }}</span>
          }
          @if (coda.totale(); as n) {
            <span data-testid="da-inviare"><ion-icon name="cloud-upload-outline" /> {{ n === 1 ? '1 intervento da inviare' : n + ' interventi da inviare' }}</span>
            <ion-button size="small" [fill]="connessione.online() ? 'solid' : 'outline'" [color]="connessione.online() ? 'primary' : 'light'"
              (click)="inviaOra()" [disabled]="invioInCorso()" data-testid="invia-ora">Invia ora</ion-button>
          }
        </div>
      }
      <ion-tabs (ionTabsDidChange)="evidenziaGestione($event.tab, barra)">
        <ion-tab-bar #barra slot="bottom">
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
  readonly connessione = inject(ConnessioneService);
  readonly coda = inject(CodaService);
  readonly notifiche = inject(NotificheService);
  readonly sblocco = inject(SbloccoService);
  private readonly uscita = inject(UscitaService);
  private readonly toast = inject(ToastController);
  private readonly sincronizzazione = inject(SincronizzazioneService);
  private readonly router = inject(Router);
  private readonly alert = inject(AlertController);
  private readonly menu = inject(MenuController);
  private readonly modal = inject(ModalController);

  readonly invioInCorso = signal(false);
  /** Preferenza del dipendente nell'azienda corrente; null finché non è letta (o se non si riesce a leggerla). */
  readonly promemoriaAttivi = signal<boolean | null>(null);

  /** "Offline · dati del 09/12 alle 07:42". */
  readonly testoOffline = computed(() => {
    const d = this.sincronizzazione.datiDel();
    return d ? `Offline · dati del ${giornoEOra(d)}` : 'Offline';
  });

  readonly schede = computed<Scheda[]>(() => {
    const corrente = this.azienda.corrente();
    if (!corrente) return [];
    const elenco: Scheda[] = [];
    if (corrente.registraOre) elenco.push({ tab: 'oggi', etichetta: 'Oggi', icona: 'leaf-outline' });
    if (corrente.ruolo === 'Amministratore') {
      elenco.push(
        { tab: 'pianificazione', etichetta: 'Pianificazione', icona: 'calendar-number-outline' },
        { tab: 'gestione', etichetta: 'Gestione', icona: 'grid-outline' },
        { tab: 'impostazioni', etichetta: 'Impostazioni', icona: 'settings-outline' },
      );
    } else {
      elenco.push({ tab: 'storico', etichetta: 'Storico', icona: 'time-outline' });
    }
    return elenco;
  });

  constructor() {
    addIcons({
      leafOutline, timeOutline, gridOutline, settingsOutline, businessOutline, logOutOutline,
      cloudOfflineOutline, cloudUploadOutline, calendarNumberOutline,
    });
    // Da qui cache e coda seguono rete e azienda corrente (anche senza rete: l'app si apre con i dati locali).
    this.sincronizzazione.avvia();
    void this.notifiche.aggiornaAllAvvio();
  }

  /**
   * Le funzioni dell'area "Gestione" hanno indirizzi propri, senza un pulsante: Ionic lascerebbe la barra senza
   * selezione. L'evento arriva dopo la sua assegnazione, quindi qui la si sostituisce.
   */
  evidenziaGestione(segmento: string, barra: IonTabBar) {
    if (this.azienda.corrente()?.ruolo === 'Amministratore' && AREE_GESTIONE.some((a) => a.tab === segmento))
      barra.selectedTab = 'gestione';
  }

  async collegaCalendario() {
    await this.menu.close();
    await (await this.modal.create({ component: ModaleCalendario })).present();
  }

  /** All'apertura del menu: la preferenza dell'azienda corrente (cambia con l'azienda). */
  async caricaPreferenze() {
    if (!this.azienda.registraOre()) return;
    try {
      this.promemoriaAttivi.set((await this.notifiche.preferenze()).promemoriaAttivi);
    } catch {
      this.promemoriaAttivi.set(null);
    }
  }

  async impostaPromemoria(attivi: boolean) {
    try {
      this.promemoriaAttivi.set((await this.notifiche.salvaPreferenze({ promemoriaAttivi: attivi })).promemoriaAttivi);
    } catch {
      this.promemoriaAttivi.set(!attivi);
      await (await this.toast.create({ message: 'Preferenza non salvata: riprova', duration: 3000, color: 'danger', position: 'top' })).present();
    }
  }

  async attivaNotifiche() {
    if (!(await this.notifiche.attiva()) && this.notifiche.stato() !== 'bloccate')
      await (await this.toast.create({ message: 'Notifiche non attivate: riprova', duration: 3000, color: 'danger', position: 'top' })).present();
  }

  async cambia(id: number) {
    if (id === this.azienda.aziendaId()) return;
    await this.azienda.imposta(id);
    // Si riparte dalla scheda iniziale: le pagine si ricaricano con ruolo e dati della nuova azienda.
    await this.router.navigateByUrl('/' + this.azienda.tabIniziale(), { replaceUrl: true });
  }

  /** Interruttore dello sblocco biometrico: se l'attivazione è annullata torna spento. */
  async impostaSblocco(evento: CustomEvent<{ checked: boolean }>): Promise<void> {
    const interruttore = evento.target as HTMLIonToggleElement;
    if (!evento.detail.checked) {
      this.sblocco.disattiva();
      return;
    }
    if (!(await this.sblocco.attiva())) {
      interruttore.checked = false;
      return;
    }
    await (
      await this.toast.create({
        message: 'Sblocco con impronta attivo su questo dispositivo',
        duration: 3000,
        color: 'success',
        position: 'top',
      })
    ).present();
  }

  /** "Invia ora": la coda subito, poi le copie locali. */
  async inviaOra() {
    this.invioInCorso.set(true);
    try {
      await this.coda.inviaOra();
      await this.sincronizzazione.aggiorna();
    } finally {
      this.invioInCorso.set(false);
    }
  }

  /** Con interventi non inviati (in qualunque azienda) si chiede conferma: uscendo, la coda va persa. */
  async esci() {
    const n = await this.uscita.contaNonInviati();
    if (n > 0) {
      const a = await this.alert.create({
        header: 'Uscire?',
        message: avvisoNonInviati(n),
        buttons: [
          { text: 'Annulla', role: 'cancel', htmlAttributes: { 'data-testid': 'annulla-uscita' } },
          { text: 'Esci comunque', role: 'destructive', htmlAttributes: { 'data-testid': 'esci-comunque' } },
        ],
      });
      await a.present();
      if ((await a.onDidDismiss()).role !== 'destructive') {
        await this.menu.close();
        return;
      }
    }
    await this.uscita.esegui();
  }
}

import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonMenu,
  IonMenuButton,
  IonRouterOutlet,
  IonSelect,
  IonSelectOption,
  IonSplitPane,
  IonTitle,
  IonToggle,
  IonToolbar,
  ToastController,
  MenuController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { chevronBackOutline, chevronForwardOutline } from 'ionicons/icons';
import { filter, map } from 'rxjs';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { SbloccoService } from '../../core/sblocco.service';
import { SessioneService } from '../../core/sessione.service';
import { UscitaService } from '../../core/uscita.service';

import { LogoAziendaComponent } from './logo-azienda.component';

/** Chiave del dispositivo: la scelta non va al server e vale per tutte le aziende. */
export const CHIAVE_MENU_COMPRESSO = 'menu-compresso';

interface Voce {
  percorso: string;
  etichetta: string;
  testid: string;
}

/**
 * Cornice dell'app. Nell'area Gestione il menu laterale resta aperto da 992 px e si richiama sotto; nell'area Officina
 * (schede in basso) il menu contiene solo le azioni dell'account.
 */
@Component({
  selector: 'app-shell',
  imports: [
    RouterLink,
    RouterLinkActive,
    IonSplitPane,
    IonMenu,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonLabel,
    IonButton,
    IonButtons,
    IonIcon,
    IonMenuButton,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonRouterOutlet,
    LogoAziendaComponent,
  ],
  styles: `
    /* L'outlet è assoluto sull'intera pagina: lo si mette sotto l'intestazione. */
    .contenuto {
      position: relative;
      flex: 1 1 auto;
    }
    /* In stile iOS il titolo è centrato sopra tutta la barra: un logo largo lo coprirebbe. */
    ion-title.ios {
      position: static;
      padding-inline: 8px;
      text-align: start;
    }
    app-logo-azienda {
      margin-inline-end: 4px;
    }
    /* Il pulsante serve solo dove il menu può stare affiancato (da 992 px). */
    .comprimi {
      display: none;
    }
    @media (min-width: 992px) {
      .comprimi {
        display: inline-flex;
      }
    }
    ion-item.attiva {
      --color: var(--ion-color-primary);
      font-weight: 600;
    }
  `,
  template: `
    <ion-split-pane contentId="principale" [when]="area() === 'gestione' && !menuCompresso() ? 'lg' : false">
      <ion-menu contentId="principale">
        <ion-header
          ><ion-toolbar><ion-title>Menu</ion-title></ion-toolbar></ion-header
        >
        <ion-content>
          <ion-list>
            @for (v of voci(); track v.percorso) {
              <ion-item
                button
                [routerLink]="v.percorso"
                (click)="chiudiMenu()"
                routerLinkActive="attiva"
                [routerLinkActiveOptions]="{ exact: v.percorso === '/gestione' }"
                [detail]="false"
                [attr.data-testid]="v.testid"
                ><ion-label>{{ v.etichetta }}</ion-label></ion-item
              >
            }
            <ion-item button (click)="esci()" data-testid="menu-esci"><ion-label>Esci</ion-label></ion-item>
            @if (sblocco.disponibile()) {
              <ion-item>
                <ion-toggle
                  [checked]="sblocco.attivo()"
                  (ionChange)="impostaSblocco($event)"
                  data-testid="menu-sblocco"
                >
                  Sblocco con impronta o volto
                </ion-toggle>
              </ion-item>
            }
          </ion-list>
        </ion-content>
      </ion-menu>

      <div class="ion-page" id="principale">
        <ion-header>
          <ion-toolbar color="primary">
            <ion-buttons slot="start">
              <ion-menu-button data-testid="apri-menu" />
              @if (area() === 'gestione') {
                <ion-button
                  class="comprimi"
                  data-testid="comprimi-menu"
                  [attr.aria-label]="menuCompresso() ? 'Riapri il menu laterale' : 'Comprimi il menu laterale'"
                  (click)="commutaMenu()"
                >
                  <ion-icon
                    slot="icon-only"
                    [name]="menuCompresso() ? 'chevron-forward-outline' : 'chevron-back-outline'"
                  />
                </ion-button>
              }
            </ion-buttons>
            <app-logo-azienda
              slot="start"
              [aziendaId]="azienda.aziendaId()"
              [versione]="azienda.corrente()?.logoVersione ?? null"
              [nome]="azienda.corrente()?.ragioneSociale ?? 'Allestimenti'"
            />
            @if (azienda.piuAziende()) {
              <ion-select
                slot="end"
                aria-label="Azienda"
                interface="popover"
                data-testid="selettore-azienda"
                [value]="azienda.aziendaId()"
                (ionChange)="cambia($event.detail.value)"
              >
                @for (a of azienda.aziende(); track a.id) {
                  <ion-select-option [value]="a.id">{{ a.ragioneSociale }}</ion-select-option>
                }
              </ion-select>
            } @else {
              <ion-title data-testid="nome-azienda">{{
                azienda.corrente()?.ragioneSociale ?? 'Allestimenti'
              }}</ion-title>
            }
          </ion-toolbar>
        </ion-header>
        <div class="contenuto"><ion-router-outlet /></div>
      </div>
    </ion-split-pane>
  `,
})
export class ShellPage {
  readonly azienda = inject(AziendaCorrenteService);
  readonly sessione = inject(SessioneService);
  readonly sblocco = inject(SbloccoService);
  private readonly uscita = inject(UscitaService);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);
  private readonly menu = inject(MenuController);

  private readonly indirizzo = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );
  readonly area = computed<'gestione' | 'officina'>(() =>
    this.indirizzo().startsWith('/officina') ? 'officina' : 'gestione',
  );

  /** Solo le voci che il ruolo nell'azienda corrente permette. */
  readonly voci = computed<Voce[]>(() => {
    const voci: Voce[] = [];
    const voce = (percorso: string, etichetta: string, testid: string) => voci.push({ percorso, etichetta, testid });
    const admin = this.azienda.amministratore();
    if (this.area() === 'gestione') {
      if (this.azienda.gestione()) {
        voce('/gestione', 'Inizio', 'menu-inizio');
        voce('/gestione/pianificazione', 'Pianificazione', 'menu-pianificazione');
        voce('/gestione/soggetti', 'Clienti e fornitori', 'menu-soggetti');
        voce('/gestione/veicoli', 'Veicoli', 'menu-veicoli');
        voce('/gestione/preventivi', 'Preventivi', 'menu-preventivi');
        voce('/gestione/commesse', 'Commesse', 'menu-commesse');
        voce('/gestione/fatture', 'Fatture', 'menu-fatture');
        voce('/gestione/scadenzario', 'Scadenzario', 'menu-scadenzario');
        if (admin) voce('/gestione/risultati', 'Risultati', 'menu-risultati');
      }
      if (admin) voce('/gestione/dipendenti', 'Dipendenti e collaboratori', 'menu-dipendenti');
      if (admin) voce('/gestione/collaboratori', 'Collaboratori', 'menu-collaboratori');
      if (admin) voce('/gestione/ore', 'Ore e mesi', 'menu-ore');
      if (admin) voce('/gestione/stipendi', 'Stipendi', 'menu-stipendi');
      if (this.azienda.gestione()) {
        voce('/gestione/articoli', 'Articoli', 'menu-articoli');
        voce('/gestione/listini', 'Listini', 'menu-listini');
        voce('/gestione/magazzino', 'Magazzino', 'menu-magazzino');
        voce('/gestione/acquisti', 'Acquisti', 'menu-acquisti');
        voce('/gestione/configurazione', 'Configurazione', 'menu-configurazione');
      }
      if (admin) voce('/gestione/impostazioni', 'Impostazioni', 'menu-impostazioni');
      if (this.azienda.officina() && this.azienda.gestione()) voce('/officina', 'Passa a Officina', 'menu-officina');
    } else if (this.azienda.gestione()) {
      voce('/gestione', 'Passa a Gestione', 'menu-gestione');
    }
    // Notifiche e calendario sono del dipendente: servono un'azienda corrente.
    if (this.azienda.corrente()) voce('/profilo', 'Profilo', 'menu-profilo');
    if (this.sessione.gestore()) voce('/gestione/piattaforma', 'Piattaforma', 'menu-piattaforma');
    return voci;
  });

  readonly menuCompresso = signal(leggiCompresso());

  constructor() {
    addIcons({ chevronBackOutline, chevronForwardOutline });
  }

  /** Comprime o riapre il menu affiancato e ricorda la scelta sul dispositivo. */
  commutaMenu() {
    const valore = !this.menuCompresso();
    this.menuCompresso.set(valore);
    try {
      localStorage.setItem(CHIAVE_MENU_COMPRESSO, valore ? '1' : '0');
    } catch {
      // Archivio non disponibile (navigazione privata): la scelta vale per la sessione.
    }
  }

  /** Non fa nulla se il menu è affiancato o già chiuso: a differenza di un "toggle", non lo apre mai. */
  chiudiMenu() {
    void this.menu.close();
  }

  async cambia(id: number) {
    if (id === this.azienda.aziendaId()) return;
    await this.azienda.imposta(id);
    // Si riparte dalla pagina iniziale del ruolo nella nuova azienda.
    await this.router.navigateByUrl(this.azienda.paginaIniziale(), { replaceUrl: true });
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

  async esci() {
    await this.menu.close();
    await this.uscita.esegui();
  }
}

function leggiCompresso(): boolean {
  try {
    return localStorage.getItem(CHIAVE_MENU_COMPRESSO) === '1';
  } catch {
    return false;
  }
}

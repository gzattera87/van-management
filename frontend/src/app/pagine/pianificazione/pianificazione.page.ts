import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal, viewChild, DestroyRef, type WritableSignal } from '@angular/core';
import { addIcons } from 'ionicons';
import { add, chevronBack, chevronForward, sparklesOutline } from 'ionicons/icons';
import {
  AlertController, IonBadge, IonButton, IonButtons, IonChip, IonContent, IonFab, IonFabButton, IonFooter, IonHeader, IonIcon,
  IonItem, IonLabel, IonList, IonListHeader, IonNote, IonSegment, IonSegmentButton, IonSelect, IonSelectOption, IonTitle,
  IonToolbar, ModalController, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { daIso, dataIt, durata, etichettaGiorno, etichettaMese, oggiIso, oraBreve, spostaGiorni } from '../../core/formati';
import {
  AssegnazioneLavoro, GiornoOccupazione, LavoroPianificato, MotivoNonCollocata, Occupazione, OccupazioneDipendente,
  SegnalazioneProposta, Simulazione,
} from '../../core/modelli';
import {
  chiaveCella, giorniMese, giorniSettimana, lunediDi, occupazioneAnteprima, perDipendente, perGiorno, PersonaGriglia,
  PianificazioneService, primoDelMese, PropostaIndicizzata, propostePerCella, spostaMesi, weekend,
} from '../../core/pianificazione.service';
import { IndicatoreOccupazioneComponent } from './indicatore-occupazione.component';
import { ModaleLavoro } from './lavoro-pianificato.modal';
import { ListaLavoriComponent } from './lista-lavori.component';

/** Sotto questa larghezza la griglia non ci sta: si passa all'elenco per giorno. */
const SCHERMO_LARGO = '(min-width: 900px)';

/** Preferenza del dispositivo (non dell'azienda): la vista con cui si riapre la schermata. */
export const CHIAVE_VISTA = 'pianificazione.vista';
export type VistaPianificazione = 'settimana' | 'mese' | 'lista';

const INTESTAZIONI_MESE = ['Lun', 'Mar', 'Mer', 'Gio', 'Ven', 'Sab', 'Dom'];

const comeVista = (v: unknown): VistaPianificazione => (v === 'mese' || v === 'lista' ? v : 'settimana');

function vistaSalvata(): VistaPianificazione {
  try {
    return comeVista(localStorage.getItem(CHIAVE_VISTA));
  } catch {
    return 'settimana';
  }
}

const STATI = {
  DaFare: { testo: 'Da fare', colore: 'primary' },
  Svolto: { testo: 'Svolto', colore: 'success' },
  NonSvolto: { testo: 'Non svolto', colore: 'danger' },
} as const;

const SEGNALAZIONI: Record<SegnalazioneProposta, string> = {
  Scaduta: 'Scaduta',
  NonAlPreferito: 'Non al preferito',
  PosizioneSconosciuta: 'Posizione sconosciuta',
};
const MOTIVI: Record<MotivoNonCollocata, string> = {
  InizioDopoLaSettimana: 'Inizio dopo la settimana',
  CapienzaInsufficienteEntroScadenza: 'Capienza insufficiente entro la scadenza',
  CapienzaInsufficiente: 'Capienza insufficiente',
  AnagraficaDisattivata: 'Cliente, indirizzo o attività disattivati',
  ResiduoSottoIlPasso: 'Residuo inferiore al passo di arrotondamento',
};

/** Rimette nel controllo il valore di prima, quando il cambio viene annullato. */
function ripristina(controllo: EventTarget | null | undefined, valore: unknown) {
  if (controllo) (controllo as EventTarget & { value: unknown }).value = valore;
}

/**
 * Pianificazione (Amministratore). Settimana: griglia dipendenti × giorni su schermo largo, elenco per giorno sul
 * telefono, con lo stato di ogni assegnato. Mese: un riquadro per giorno con il numero di lavori. In entrambe
 * l'occupazione delle giornate (ore pianificate su capienza); filtri per dipendente e cliente. Lista: i lavori da fare.
 * Nella settimana "Simula settimana" mostra le proposte in anteprima, da rivedere e confermare.
 */
@Component({
  selector: 'app-pianificazione',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonList, IonListHeader, IonItem, IonLabel,
    IonNote, IonChip, IonBadge, IonSelect, IonSelectOption, IonFab, IonFabButton, IonSegment, IonSegmentButton,
    IonFooter, IndicatoreOccupazioneComponent, ListaLavoriComponent,
  ],
  styles: `
    .filtri { display: flex; flex-wrap: wrap; }
    .filtri ion-item { flex: 1 1 200px; }
    ion-chip { margin: 4px 4px 0 0; }
    .annullato h2, .voce.annullato strong { text-decoration: line-through; }
    .griglia { overflow-x: auto; padding: 8px; }
    table { border-collapse: collapse; width: 100%; table-layout: fixed; min-width: 860px; }
    th, td { border: 1px solid var(--ion-color-light-shade); padding: 4px; vertical-align: top; text-align: left; }
    th:first-child { width: 130px; }
    .voce {
      display: block; width: 100%; text-align: left; margin-bottom: 4px; padding: 4px 6px; border: 0; border-radius: 6px;
      background: var(--ion-color-light); color: inherit; font: inherit; font-size: 0.8rem; cursor: pointer;
      border-left: 4px solid var(--ion-color-primary);
    }
    .voce.Svolto { border-left-color: var(--ion-color-success); }
    .voce.NonSvolto { border-left-color: var(--ion-color-danger); }
    .voce.annullato { border-left-color: var(--ion-color-medium); }
    td > ion-button { --padding-start: 4px; --padding-end: 4px; }
    th app-occupazione, td > app-occupazione { margin: 2px 0 6px; font-weight: normal; }
    ion-list-header ion-label app-occupazione { max-width: 220px; margin-top: 4px; }
    .occupazione-dipendenti { display: flex; flex-wrap: wrap; gap: 4px 12px; padding: 4px 16px 8px; }
    .occupazione-dipendenti > span { display: flex; align-items: center; gap: 6px; font-size: 0.8rem; }
    .occupazione-dipendenti app-occupazione { width: 90px; }
    .mese { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 4px; padding: 8px; }
    .mese > div { text-align: center; font-size: 0.75rem; color: var(--ion-color-medium); }
    .mese button {
      display: flex; flex-direction: column; gap: 4px; min-height: 64px; padding: 3px 5px; border: 1px solid var(--ion-color-light-shade);
      border-radius: 6px; background: none; color: inherit; font: inherit; text-align: left; min-width: 0; overflow: hidden;
    }
    .fuori { opacity: 0.45; }
    .oggi { border-color: var(--ion-color-primary) !important; color: var(--ion-color-primary) !important; }
    .mese b { font-size: 0.7rem; font-weight: normal; color: var(--ion-color-medium); }
    .mese app-occupazione { margin-top: auto; }
    .voce.proposta { border: 1px dashed var(--ion-color-tertiary); border-left-width: 4px; background: none; }
    .voce.proposta.esclusa { opacity: 0.45; border-left-style: dashed; }
    .voce.proposta.esclusa strong { text-decoration: line-through; }
    .voce.proposta ion-badge { margin: 2px 4px 0 0; }
    ion-list .voce.proposta { margin: 4px 16px; width: calc(100% - 32px); }
    .barra-anteprima { padding: 4px 12px; max-height: 40vh; overflow-y: auto; }
    .barra-anteprima .azioni { display: flex; flex-wrap: wrap; align-items: center; justify-content: flex-end; gap: 4px; }
    .barra-anteprima .azioni strong { margin-right: auto; }
    .barra-anteprima ul { margin: 4px 0; padding-left: 20px; font-size: 0.85rem; }
    summary { cursor: pointer; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          @if (vista() === 'mese') {
            <ion-button (click)="sposta(-1)" [disabled]="confermando()" aria-label="Mese precedente" data-testid="mese-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
          } @else if (vista() === 'settimana') {
            <ion-button (click)="sposta(-1)" [disabled]="confermando()" aria-label="Settimana precedente" data-testid="settimana-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
          }
        </ion-buttons>
        <ion-title class="ion-text-center" [attr.data-testid]="vista() === 'mese' ? 'mese' : 'settimana'">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          @if (vista() === 'mese') {
            <ion-button (click)="sposta(1)" [disabled]="confermando()" aria-label="Mese successivo" data-testid="mese-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
            <ion-button (click)="vaiAOggi()" [disabled]="confermando()" data-testid="questo-mese">Oggi</ion-button>
          } @else if (vista() === 'settimana') {
            <ion-button (click)="sposta(1)" [disabled]="confermando()" aria-label="Settimana successiva" data-testid="settimana-successiva"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
            <ion-button (click)="vaiAOggi()" [disabled]="confermando()" data-testid="questa-settimana">Oggi</ion-button>
          }
        </ion-buttons>
      </ion-toolbar>
      <ion-toolbar>
        <ion-segment [value]="vista()" [disabled]="confermando()" (ionChange)="cambiaVista($event.detail.value, $event.target)" data-testid="selettore-vista">
          <ion-segment-button value="settimana" data-testid="vista-settimana"><ion-label>Settimana</ion-label></ion-segment-button>
          <ion-segment-button value="mese" data-testid="vista-mese"><ion-label>Mese</ion-label></ion-segment-button>
          <ion-segment-button value="lista" data-testid="vista-lista"><ion-label>Lista</ion-label></ion-segment-button>
        </ion-segment>
      </ion-toolbar>
      @if (vista() === 'settimana' && !anteprima()) {
        <ion-toolbar>
          <ion-buttons slot="end">
            <ion-button (click)="simula()" [disabled]="simulando() || settimanaPassata()" data-testid="simula-settimana">
              <ion-icon slot="start" name="sparkles-outline" />Simula settimana
            </ion-button>
          </ion-buttons>
        </ion-toolbar>
      }
    </ion-header>

    <ion-content>
      @if (vista() === 'lista') {
        <app-lista-lavori [persone]="persone()" />
      } @else {
      <div class="filtri">
        <ion-item>
          <ion-select label="Dipendente" interface="action-sheet" [value]="dipendenteId()" [disabled]="simulando() || confermando()" (ionChange)="filtraDipendente($event.detail.value, $event.target)" data-testid="filtro-dipendente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (p of persone(); track p.dipendenteId) { <ion-select-option [value]="p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select label="Cliente" interface="action-sheet" [value]="clienteId()" [disabled]="simulando() || confermando()" (ionChange)="filtraCliente($event.detail.value, $event.target)" data-testid="filtro-cliente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (c of clienti(); track c.id) { <ion-select-option [value]="c.id">{{ c.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
      </div>
      }

      @if (vista() === 'mese') {
        <div class="mese" data-testid="griglia-mese">
            @for (n of intestazioniMese; track n) { <div aria-hidden="true">{{ n }}</div> }
            @for (g of giorniDelMese(); track g.data) {
              <button type="button" [class.fuori]="g.fuori" [class.oggi]="g.oggi" (click)="apriGiorno(g.data)"
                [attr.aria-label]="g.descrizione" [attr.data-testid]="'giorno-mese-' + g.data">
                <strong>{{ g.numero }}</strong>
                @if (g.lavori) { <b data-testid="lavori-giorno">{{ g.lavori === 1 ? '1 lavoro' : g.lavori + ' lavori' }}</b> }
                @if (g.occupazione; as o) {
                  <app-occupazione compatto [minuti]="o.minutiPianificati" [capienza]="o.minutiCapienza" [stima]="o.stima" />
                }
              </button>
            }
        </div>
      } @else if (vista() === 'settimana' && largo()) {
        <div class="griglia" data-testid="griglia">
          <table>
            <thead>
              <tr>
                <th>Dipendente</th>
                @for (g of giorni(); track g) {
                  <th [attr.data-testid]="'intestazione-' + g">
                    {{ etichetta(g) }}
                    @if (occupazioneGiorno(g); as o) {
                      <app-occupazione compatto [minuti]="o.minutiPianificati" [capienza]="o.minutiCapienza" [stima]="o.stima" />
                    }
                  </th>
                }
              </tr>
            </thead>
            <tbody>
              @for (r of righe(); track r.persona.dipendenteId) {
                <tr [attr.data-testid]="'riga-dipendente-' + r.persona.dipendenteId">
                  <th scope="row">{{ r.persona.nome }} {{ r.persona.cognome }}</th>
                  @for (c of r.celle; track c.data) {
                    <td [attr.data-testid]="'cella-' + r.persona.dipendenteId + '-' + c.data">
                      @if (occupazioneDipendente(c.data, r.persona.dipendenteId); as o) {
                        <app-occupazione compatto [minuti]="o.minutiPianificati" [capienza]="o.minutiCapienza" [stima]="o.stima" />
                      }
                      @for (v of c.voci; track v.lavoro.id) {
                        <button type="button" class="voce" [class]="v.assegnazione.stato" [class.annullato]="v.lavoro.stato === 'Annullato'"
                          (click)="apri(v.lavoro)" [disabled]="!!anteprima()" data-testid="voce-griglia">
                          <strong>{{ v.lavoro.oraInizio ? ora(v.lavoro.oraInizio) + ' · ' : '' }}{{ v.lavoro.clienteNome }}</strong><br />
                          {{ v.lavoro.indirizzoEtichetta ?? v.lavoro.indirizzo }}<br />
                          {{ descriviStato(v.lavoro, v.assegnazione) }}
                        </button>
                      }
                      @for (p of proposteDi(r.persona.dipendenteId, c.data); track p.indice) {
                        <button type="button" class="voce proposta" [class.esclusa]="esclusi().has(p.indice)"
                          [attr.aria-pressed]="!esclusi().has(p.indice)" (click)="alterna(p.indice)" data-testid="proposta">
                          <strong>{{ ora(p.proposta.oraInizio) }} · {{ p.proposta.clienteNome }}</strong><br />
                          {{ p.proposta.descrizione }} · {{ durata(p.proposta.minuti) }}<br />
                          <ion-badge color="tertiary">{{ esclusi().has(p.indice) ? 'Esclusa' : 'Proposta' }}</ion-badge>
                          @for (x of p.proposta.segnalazioni; track x) { <ion-badge color="warning">{{ segnalazioni[x] }}</ion-badge> }
                        </button>
                      }
                      @if (!anteprima()) {
                        <ion-button fill="clear" size="small" aria-label="Pianifica" (click)="nuovo(c.data, r.persona.dipendenteId)"><ion-icon slot="icon-only" name="add" /></ion-button>
                      }
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else if (vista() === 'settimana') {
        <ion-list lines="full">
          @for (g of elenco(); track g.data) {
            <ion-list-header data-testid="giorno-pianificazione" [id]="'giorno-' + g.data">
              <ion-label>
                {{ etichetta(g.data) }}
                @if (occupazioneGiorno(g.data); as o) {
                  <app-occupazione [minuti]="o.minutiPianificati" [capienza]="o.minutiCapienza" [stima]="o.stima" />
                }
              </ion-label>
              @if (!anteprima()) {
                <ion-button fill="clear" (click)="nuovo(g.data)" [attr.aria-label]="'Pianifica ' + etichetta(g.data)"><ion-icon slot="icon-only" name="add" /></ion-button>
              }
            </ion-list-header>
            @if (dettaglioGiorno(g.data); as dettaglio) {
              <div class="occupazione-dipendenti" [attr.data-testid]="'occupazione-dipendenti-' + g.data">
                @for (d of dettaglio; track d.dipendenteId) {
                  <span [attr.data-testid]="'occupazione-dipendente-' + d.dipendenteId">
                    {{ nomeDi(d.dipendenteId) }}
                    <app-occupazione compatto [minuti]="d.minutiPianificati" [capienza]="d.minutiCapienza" [stima]="d.stima" />
                  </span>
                }
              </div>
            }
            @for (l of g.lavori; track l.id) {
              <ion-item button (click)="apri(l)" [disabled]="!!anteprima()" [class.annullato]="l.stato === 'Annullato'" data-testid="voce-lavoro">
                <ion-label class="ion-text-wrap">
                  <h2>{{ l.oraInizio ? ora(l.oraInizio) + ' · ' : '' }}{{ l.clienteNome }}{{ l.indirizzoEtichetta ? ' · ' + l.indirizzoEtichetta : '' }}</h2>
                  <p>{{ l.indirizzo }}</p>
                  @if (l.stato === 'Annullato') { <ion-badge color="medium">Annullato</ion-badge> }
                  @for (a of l.dipendenti; track a.dipendenteId) {
                    <ion-chip [color]="colore(l, a)" [attr.data-testid]="'stato-' + a.dipendenteId">{{ a.nome }} · {{ descriviStato(l, a) }}</ion-chip>
                  }
                </ion-label>
              </ion-item>
            } @empty {
              @if (!proposteDelGiorno(g.data).length) { <ion-item lines="none"><ion-note>Nessun lavoro</ion-note></ion-item> }
            }
            @for (p of proposteDelGiorno(g.data); track p.indice) {
              <button type="button" class="voce proposta" [class.esclusa]="esclusi().has(p.indice)"
                [attr.aria-pressed]="!esclusi().has(p.indice)" (click)="alterna(p.indice)" data-testid="proposta">
                <strong>{{ ora(p.proposta.oraInizio) }} · {{ p.proposta.clienteNome }} · {{ nomeDi(p.proposta.dipendenteId) }}</strong><br />
                {{ p.proposta.descrizione }} · {{ durata(p.proposta.minuti) }}<br />
                <ion-badge color="tertiary">{{ esclusi().has(p.indice) ? 'Esclusa' : 'Proposta' }}</ion-badge>
                @for (x of p.proposta.segnalazioni; track x) { <ion-badge color="warning">{{ segnalazioni[x] }}</ion-badge> }
              </button>
            }
          }
        </ion-list>
      }

      @if (!anteprima()) {
        <ion-fab slot="fixed" vertical="bottom" horizontal="end">
          <ion-fab-button (click)="nuovo()" aria-label="Nuovo lavoro" data-testid="nuovo-lavoro"><ion-icon name="add" /></ion-fab-button>
        </ion-fab>
      }
    </ion-content>

    @if (anteprima(); as a) {
      <ion-footer>
        <div class="barra-anteprima" data-testid="barra-anteprima">
          @if (!a.proposte.length) {
            <p data-testid="nessuna-proposta">Nessun lavoro da proporre per questa settimana</p>
          }
          @if (a.nonCollocate.length) {
            <details data-testid="non-collocate">
              <summary>Non collocati: {{ a.nonCollocate.length }}</summary>
              <ul>
                @for (n of a.nonCollocate; track n.lavoroDaFareId) {
                  <li>{{ n.descrizione }} · {{ durata(n.minutiNonCollocati) }} · {{ motivi[n.motivo] }}</li>
                }
              </ul>
            </details>
          }
          @if (conflitto()) {
            <ion-note color="danger" role="alert" data-testid="conflitto">{{ conflitto() }}</ion-note>
          }
          <div class="azioni">
            @if (a.proposte.length) { <strong data-testid="riepilogo">{{ riepilogo() }}</strong> }
            <ion-button fill="outline" color="medium" (click)="scarta()" [disabled]="confermando()" data-testid="scarta-proposta">Scarta</ion-button>
            @if (conflitto()) {
              <ion-button (click)="simula()" [disabled]="simulando()" data-testid="rilancia-simulazione">Rilancia simulazione</ion-button>
            } @else if (a.proposte.length) {
              <ion-button (click)="conferma()" [disabled]="confermando() || !incluse().length" data-testid="conferma-proposta">Conferma</ion-button>
            }
          </div>
        </div>
      </ion-footer>
    }`,
})
export class PianificazionePage implements ViewWillEnter {
  private readonly api = inject(PianificazioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);
  private readonly alert = inject(AlertController);
  private readonly lista = viewChild(ListaLavoriComponent);

  readonly durata = durata;
  readonly segnalazioni = SEGNALAZIONI;
  readonly motivi = MOTIVI;
  /** La proposta in anteprima: nulla è salvato finché non si conferma. */
  readonly anteprima = signal<Simulazione | null>(null);
  /** Posizioni delle proposte escluse dalla conferma. */
  readonly esclusi = signal<ReadonlySet<number>>(new Set());
  readonly simulando = signal(false);
  readonly confermando = signal(false);
  /** Il messaggio del 409: la lista è cambiata e la proposta non è più confermabile. */
  readonly conflitto = signal('');

  readonly vista = signal<VistaPianificazione>(vistaSalvata());
  readonly lunedi = signal(lunediDi(oggiIso()));
  /** Primo del mese mostrato nella vista mensile (yyyy-MM-01). */
  readonly meseCorrente = signal(primoDelMese(oggiIso()));
  readonly lavori = signal<LavoroPianificato[]>([]);
  /** null finché non arriva o se la richiesta fallisce: gli indicatori non compaiono. */
  readonly occupazione = signal<Occupazione | null>(null);
  readonly intestazioniMese = INTESTAZIONI_MESE;
  readonly dipendenteId = signal<number | null>(null);
  readonly clienteId = signal<number | null>(null);
  readonly persone = signal<PersonaGriglia[]>([]);
  readonly largo = signal(false);
  readonly ora = oraBreve;
  readonly etichetta = etichettaGiorno;

  readonly clienti = computed(() => this.clientiSrv.clienti() ?? []);
  readonly giorni = computed(() => giorniSettimana(this.lunedi()));
  readonly titolo = computed(() => {
    if (this.vista() === 'lista') return 'Lista lavori';
    if (this.vista() === 'mese') {
      const d = daIso(this.meseCorrente());
      const t = etichettaMese(d.getFullYear(), d.getMonth() + 1);
      return t.charAt(0).toUpperCase() + t.slice(1);
    }
    return `${dataIt(this.lunedi()).slice(0, 5)} – ${dataIt(spostaGiorni(this.lunedi(), 6)).slice(0, 5)}`;
  });
  /** Giorni caricati: la settimana, oppure le settimane intere del mese. */
  readonly intervallo = computed(() => (this.vista() === 'mese' ? giorniMese(this.meseCorrente()) : this.giorni()));
  /** In anteprima, per i giorni simulati vale l'occupazione con le proposte incluse. */
  private readonly occupazionePerData = computed(() => {
    const giorni = new Map((this.occupazione()?.giorni ?? []).map((g) => [g.data, g] as const));
    const a = this.anteprima();
    if (a) for (const g of occupazioneAnteprima(a, this.esclusi()).giorni) giorni.set(g.data, g);
    return giorni;
  });
  private readonly proposte = computed(() => propostePerCella(this.anteprima()?.proposte ?? []));
  readonly incluse = computed(() => (this.anteprima()?.proposte ?? []).filter((_, i) => !this.esclusi().has(i)));
  readonly riepilogo = computed(() => {
    const incluse = this.incluse();
    const ore = durata(incluse.reduce((somma, p) => somma + p.minuti, 0));
    return `${incluse.length === 1 ? '1 proposta' : incluse.length + ' proposte'} · ${ore}`;
  });
  readonly settimanaPassata = computed(() => spostaGiorni(this.lunedi(), 4) < oggiIso());
  /** Nomi per i chip dell'occupazione: le persone della griglia più chi compare nei lavori. */
  private readonly nomi = computed(() => {
    const m = new Map(this.persone().map((p) => [p.dipendenteId, p.nome]));
    for (const a of this.lavori().flatMap((l) => l.dipendenti)) if (!m.has(a.dipendenteId)) m.set(a.dipendenteId, a.nome);
    return m;
  });
  readonly giorniDelMese = computed(() => {
    const mese = this.meseCorrente().slice(0, 7);
    const oggi = oggiIso();
    const conteggi = new Map<string, number>();
    for (const l of this.lavori()) if (l.stato !== 'Annullato') conteggi.set(l.data, (conteggi.get(l.data) ?? 0) + 1);
    return giorniMese(this.meseCorrente()).map((data) => {
      const lavori = conteggi.get(data) ?? 0;
      const occupazione = this.occupazioneGiorno(data);
      const parti = [dataIt(data), lavori === 1 ? '1 lavoro' : `${lavori} lavori`];
      if (occupazione) parti.push(`occupazione ${Math.round(occupazione.minutiPianificati / 6) / 10} ore su ${Math.round(occupazione.minutiCapienza / 6) / 10}`);
      return {
        data, numero: daIso(data).getDate(), fuori: !data.startsWith(mese), oggi: data === oggi, lavori, occupazione,
        descrizione: parti.join(', '),
      };
    });
  });
  readonly elenco = computed(() => perGiorno(this.lavori(), this.giorni()));
  readonly righe = computed(() => perDipendente(this.lavori(), this.persone(), this.giorni(), this.dipendenteId()));

  constructor() {
    addIcons({ add, chevronBack, chevronForward, sparklesOutline });
    const media = window.matchMedia?.(SCHERMO_LARGO);
    if (!media) return;
    const aggiorna = () => this.largo.set(media.matches);
    aggiorna();
    media.addEventListener('change', aggiorna);
    inject(DestroyRef).onDestroy(() => media.removeEventListener('change', aggiorna));
  }

  ionViewWillEnter() {
    // Filtri e anagrafiche sono dell'azienda corrente, che può essere cambiata.
    this.dipendenteId.set(null);
    this.clienteId.set(null);
    this.chiudiAnteprima();
    void this.caricaAnagrafiche();
    void this.lista()?.ricarica();
    return this.carica();
  }

  private async caricaAnagrafiche() {
    try {
      const [dipendenti] = await Promise.all([this.anagrafiche.dipendenti(), this.clientiSrv.carica()]);
      this.persone.set(dipendenti.filter((d) => d.attivo && d.registraOre)
        .map((d) => ({ dipendenteId: d.id, nome: d.nome, cognome: d.cognome })));
    } catch {
      this.persone.set([]); // restano le persone che compaiono nei lavori
    }
  }

  /** Numero dell'ultima richiesta: le risposte (e gli errori) delle precedenti si ignorano. */
  private ultima = 0;

  /**
   * Elenco e occupazione dello stesso intervallo, in parallelo. L'occupazione non dipende dal filtro cliente (riguarda le
   * persone); se fallisce restano i lavori, senza indicatori.
   */
  async carica(): Promise<void> {
    if (this.vista() === 'lista') return; // la lista carica le proprie voci
    const giorni = this.intervallo();
    const [dal, al] = [giorni[0], giorni[giorni.length - 1]];
    const dipendenteId = this.dipendenteId();
    const n = ++this.ultima;
    const [lavori, occupazione] = await Promise.allSettled([
      this.api.elenco(dal, al, { dipendenteId, clienteId: this.clienteId() }),
      this.api.occupazione(dal, al, dipendenteId),
    ]);
    if (n !== this.ultima) return;
    this.occupazione.set(occupazione.status === 'fulfilled' ? occupazione.value : null);
    if (lavori.status === 'fulfilled') {
      this.lavori.set(lavori.value);
    } else {
      this.lavori.set([]);
      await this.avvisa(messaggioErroreApi(lavori.reason), 'danger');
    }
  }

  // --- Simulazione ---

  /** Numero dell'ultima simulazione chiesta: chiudere l'anteprima scarta anche quella in arrivo. */
  private ultimaSimulazione = 0;

  async simula(): Promise<void> {
    this.chiudiAnteprima();
    const n = this.ultimaSimulazione;
    this.simulando.set(true);
    try {
      // La proposta riguarda tutta la squadra: i filtri nasconderebbero lavori già pianificati o proposte.
      this.dipendenteId.set(null);
      this.clienteId.set(null);
      await this.carica();
      const s = await this.api.simula(this.lunedi());
      if (n === this.ultimaSimulazione) this.anteprima.set(s);
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.simulando.set(false);
    }
  }

  alterna(indice: number) {
    this.esclusi.update((e) => {
      const nuovi = new Set(e);
      if (!nuovi.delete(indice)) nuovi.add(indice);
      return nuovi;
    });
  }

  scarta() { this.chiudiAnteprima(); }

  async conferma(): Promise<void> {
    const proposte = this.incluse().map(({ lavoroDaFareId, data, oraInizio, dipendenteId, minuti }) =>
      ({ lavoroDaFareId, data, oraInizio, dipendenteId, minuti }));
    this.confermando.set(true);
    try {
      const creati = await this.api.confermaSimulazione(proposte);
      this.chiudiAnteprima();
      await this.avvisa(creati.length === 1 ? '1 lavoro pianificato' : `${creati.length} lavori pianificati`, 'success');
      await this.carica();
    } catch (e) {
      if (e instanceof HttpErrorResponse && e.status === 409) this.conflitto.set(messaggioErroreApi(e));
      else await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.confermando.set(false);
    }
  }

  proposteDi(dipendenteId: number, data: string): PropostaIndicizzata[] {
    return this.proposte().get(chiaveCella(dipendenteId, data)) ?? [];
  }

  /** Sul telefono le proposte di un giorno, per dipendente e in ordine di giro. */
  proposteDelGiorno(data: string): PropostaIndicizzata[] {
    return [...this.proposte().values()].flat().filter((p) => p.proposta.data === data);
  }

  private chiudiAnteprima() {
    this.ultimaSimulazione++;
    this.anteprima.set(null);
    this.esclusi.set(new Set());
    this.conflitto.set('');
  }

  /** Prima di cambiare ciò che si vede: se c'è una proposta si chiede conferma di scartarla. */
  private async lasciaAnteprima(): Promise<boolean> {
    // La conferma in corso crea comunque i lavori: non si può più scartare.
    if (this.confermando()) return false;
    if (this.anteprima()?.proposte.length) {
      const a = await this.alert.create({
        header: 'Scartare la proposta?',
        message: 'La simulazione non è stata confermata: nessun lavoro verrà creato.',
        buttons: [{ text: 'Indietro', role: 'cancel' }, { text: 'Scarta', role: 'destructive' }],
      });
      await a.present();
      if ((await a.onDidDismiss()).role !== 'destructive') return false;
    }
    this.chiudiAnteprima();
    return true;
  }

  /** Settimana o mese precedente (-1) o successivo (+1). */
  async sposta(verso: number): Promise<void> {
    if (!(await this.lasciaAnteprima())) return;
    if (this.vista() === 'mese') this.meseCorrente.update((m) => spostaMesi(m, verso));
    else this.lunedi.update((l) => spostaGiorni(l, 7 * verso));
    return this.carica();
  }

  async vaiAOggi(): Promise<void> {
    if (!(await this.lasciaAnteprima())) return;
    const oggi = oggiIso();
    this.lunedi.set(lunediDi(oggi));
    this.meseCorrente.set(primoDelMese(oggi));
    return this.carica();
  }

  /** L'ultima vista con un calendario; passare dalla lista non sposta né la settimana né il mese. */
  private ultimoCalendario: 'settimana' | 'mese' | null = this.vista() === 'lista' ? null : (this.vista() as 'settimana' | 'mese');

  /**
   * Dalla settimana al mese del suo lunedì; dal mese alla settimana di oggi se è il mese corrente, altrimenti a quella
   * che contiene il primo del mese.
   */
  async cambiaVista(valore: unknown, selettore?: EventTarget | null): Promise<void> {
    const nuova = comeVista(valore);
    if (nuova === this.vista()) return;
    if (!(await this.lasciaAnteprima())) {
      ripristina(selettore, this.vista());
      return;
    }
    if (nuova === 'settimana' && this.ultimoCalendario === 'mese') {
      const oggi = oggiIso();
      this.lunedi.set(lunediDi(this.meseCorrente() === primoDelMese(oggi) ? oggi : this.meseCorrente()));
    } else if (nuova === 'mese' && this.ultimoCalendario === 'settimana') {
      this.meseCorrente.set(primoDelMese(this.lunedi()));
    }
    this.impostaVista(nuova);
    await this.carica();
  }

  /** Tocco su un giorno del mese: la sua settimana, posizionata su quel giorno sul telefono. */
  async apriGiorno(data: string): Promise<void> {
    this.lunedi.set(lunediDi(data));
    this.impostaVista('settimana');
    await this.carica();
    if (!this.largo()) setTimeout(() => document.getElementById(`giorno-${data}`)?.scrollIntoView({ block: 'start' }));
  }

  private impostaVista(v: VistaPianificazione) {
    this.vista.set(v);
    if (v !== 'lista') this.ultimoCalendario = v;
    try {
      localStorage.setItem(CHIAVE_VISTA, v);
    } catch {
      // senza storage la vista vale per la sessione
    }
  }

  /** Occupazione della squadra (o del dipendente filtrato); sabato e domenica senza lavori non la mostrano. */
  occupazioneGiorno(data: string): GiornoOccupazione | undefined {
    const g = this.occupazionePerData().get(data);
    return g && (g.minutiPianificati > 0 || !weekend(data)) ? g : undefined;
  }

  occupazioneDipendente(data: string, dipendenteId: number): OccupazioneDipendente | undefined {
    const d = this.occupazionePerData().get(data)?.dipendenti.find((x) => x.dipendenteId === dipendenteId);
    return d && (d.minutiPianificati > 0 || !weekend(data)) ? d : undefined;
  }

  /** Sul telefono, sotto l'intestazione del giorno: i dipendenti con lavori o assenze. */
  dettaglioGiorno(data: string): OccupazioneDipendente[] | undefined {
    const d = this.occupazionePerData().get(data)?.dipendenti
      .filter((x) => x.minutiPianificati > 0 || x.assenteGiornata || x.minutiAssenza > 0);
    return d?.length ? d : undefined;
  }

  nomeDi(dipendenteId: number): string { return this.nomi().get(dipendenteId) ?? 'Dipendente'; }

  filtraDipendente(id: number | null, selettore?: EventTarget | null) {
    return this.filtra(this.dipendenteId, id, selettore);
  }

  filtraCliente(id: number | null, selettore?: EventTarget | null) {
    return this.filtra(this.clienteId, id, selettore);
  }

  private async filtra(filtro: WritableSignal<number | null>, id: number | null, selettore?: EventTarget | null) {
    // Durante la simulazione un filtro nasconderebbe proposte che poi si confermano.
    if (this.simulando() || this.confermando()) {
      ripristina(selettore, filtro());
      return;
    }
    // Senza anteprima il filtro vale subito: le risposte di filtri successivi devono restare in ordine.
    if (this.anteprima() && !(await this.lasciaAnteprima())) {
      ripristina(selettore, filtro());
      return;
    }
    filtro.set(id);
    await this.carica();
  }

  descriviStato(l: LavoroPianificato, a: AssegnazioneLavoro) {
    const stato = l.stato === 'Annullato' ? 'Annullato' : STATI[a.stato].testo;
    return a.assente ? `${stato} · Assente` : stato;
  }

  colore(l: LavoroPianificato, a: AssegnazioneLavoro) {
    if (l.stato === 'Annullato') return 'medium';
    return a.assente && a.stato !== 'Svolto' ? 'warning' : STATI[a.stato].colore;
  }

  /** Nella settimana (o nel mese) mostrata si propone oggi, altrimenti il suo primo giorno. */
  nuovo(data?: string, dipendenteId: number | null = null) {
    if (this.vista() === 'lista') return this.lista()?.nuova();
    const oggi = oggiIso();
    const mese = this.vista() === 'mese';
    const mostrati = mese ? giorniMese(this.meseCorrente()).filter((g) => g.startsWith(this.meseCorrente().slice(0, 7))) : this.giorni();
    const proposta = data ?? (mostrati.includes(oggi) ? oggi : mostrati[0]);
    return this.modulo({ dataIniziale: proposta, dipendenteIniziale: dipendenteId });
  }

  apri(lavoro: LavoroPianificato) { return this.modulo({ lavoro }); }

  private async modulo(componentProps: Record<string, unknown>) {
    const m = await this.modal.create({ component: ModaleLavoro, componentProps });
    await m.present();
    const { data, role } = await m.onWillDismiss<string>();
    if (role !== 'salvato') return;
    await this.avvisa(data ?? 'Salvato', 'success');
    await this.carica();
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color, position: 'top' });
    await t.present();
  }
}

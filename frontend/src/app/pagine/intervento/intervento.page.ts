import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { addIcons } from 'ionicons';
import { add, closeCircleOutline, locationOutline, refreshOutline, remove, timeOutline, trashOutline } from 'ionicons/icons';
import {
  AlertController, IonAccordion, IonAccordionGroup, IonBackButton, IonButton, IonButtons, IonChip, IonContent, IonFooter,
  IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList, IonListHeader, IonNote, IonSearchbar, IonSegment,
  IonSegmentButton, IonSelect, IonSelectOption, IonText, IonTextarea, IonTitle, IonToolbar, NavController,
  ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AgendaService } from '../../core/agenda.service';
import { messaggioAssenzeSalvate } from '../../core/assenze.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { BozzaIntervento, BozzaInterventoService } from '../../core/bozza-intervento.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { CodaService } from '../../core/coda.service';
import { ConnessioneService } from '../../core/connessione.service';
import { erroreDiRete, messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno, oggiIso } from '../../core/formati';
import { AdminInterventiService, daAdmin, InterventiService, ProposteService } from '../../core/interventi.service';
import {
  AgendaVoce, AVVISO_ASSENZA, AVVISO_OLTRE_10_ORE, ClienteOperatore, Intervento, InterventoInput, IndirizzoOperatore, Proposta, Suggerimenti,
} from '../../core/modelli';
import { NotificheService } from '../../core/notifiche.service';
import { PersonaScelta, PersoneService } from '../../core/persone.service';
import { IndirizzoVicino, PosizioneService } from '../../core/posizione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { LookupNuovoDirective, NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';
import { EsitoAssenza, ModuloAssenza } from '../oggi/modulo-assenza';

interface Riga { tipoAttivitaId: number | null; minuti: number; descrizione: string }
/** `auto`: quantità orarie proposte uguali al totale delle attività finché l'utente non la cambia. */
interface Utilizzo { attrezzaturaId: number; quantita: number | null; auto: boolean }

const NESSUNO = 'nessuno';
const PRESSIONE_LUNGA_MS = 500;
const MINUTI_INIZIALI = 60;
const NUMERO_CHIP = 6;
/** Chip delle durate: 30', 1 h, 2 h, 4 h, 8 h. */
export const DURATE_RAPIDE = [30, 60, 120, 240, 480];

const normalizza = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim();
const etichettaDurata = (m: number) => (m < 60 ? `${m}'` : `${m / 60} h`);
/** Errori dell'API o dell'app (es. proposta non più disponibile). */
/** Per registrare per un'altra persona si usano sempre le API amministrative: niente coda sul telefono. */
const SERVE_CONNESSIONE_PER_ALTRI = 'Per registrare per un\'altra persona serve la connessione';

const messaggio = (e: unknown) => (e instanceof Error && !(e instanceof HttpErrorResponse) ? e.message : messaggioErroreApi(e));
/** yyyy-MM-dd → "02/12". */
const giornoMese = (s: string) => `${s.slice(8, 10)}/${s.slice(5, 7)}`;

/** I preferiti dell'utente (ancora nel catalogo), completati con i primi del catalogo fino a 6. */
function chip<T extends { id: number }>(catalogo: T[], frequenti: number[]): T[] {
  const scelti = frequenti.map((id) => catalogo.find((x) => x.id === id)).filter((x): x is T => !!x);
  for (const x of catalogo) {
    if (scelti.length >= NUMERO_CHIP) break;
    if (!scelti.includes(x)) scelti.push(x);
  }
  return scelti.slice(0, NUMERO_CHIP);
}

/**
 * Modulo dell'intervento (pagina intera per lo spazio su smartphone): cliente e indirizzo (proposto dalla posizione o
 * dai recenti), "Come l'ultima volta", attività con chip e stepper della durata, attrezzature, mezzo, colleghi presenti
 * e una sezione "Altro" con note e km manuali. Salva sempre visibile in fondo; il nuovo intervento resta in bozza.
 * Con la rotta `/mese/intervento/:id` (data `admin`) l'Amministratore corregge l'intervento di un dipendente;
 * con `?proposta=<id>` si conferma una proposta di un collega modificandone le durate; con `?lavoro=<id>` si registra
 * un lavoro pianificato, precompilato e collegato (la bozza non si usa né si tocca).
 * Con la rotta `/oggi/aggiungi` (data `schede`, dal "+" di Oggi) una seconda scheda registra ferie e permessi.
 * L'Amministratore sceglie la "Persona" per cui registrare (`?dipendente=<id>`, dal filtro di Oggi): con un'altra persona
 * (`perConto`) legge e salva con le API amministrative e non usa colleghi presenti né coda offline.
 */
@Component({
  selector: 'app-intervento',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonBackButton, IonTitle, IonButton, IonIcon, IonContent, IonList, IonListHeader,
    IonItem, IonLabel, IonNote, IonSearchbar, IonSelect, IonSelectOption, IonSegment, IonSegmentButton, IonInput,
    IonTextarea, IonAccordionGroup, IonAccordion, IonText, IonFooter, IonChip, ModuloAssenza, LookupNuovoDirective,
  ],
  styles: `
    .stepper { display: flex; align-items: center; gap: 4px; }
    .stepper strong { min-width: 64px; text-align: center; font-size: 1.1rem; }
    .stepper ion-button { --padding-start: 10px; --padding-end: 10px; touch-action: manipulation; user-select: none; }
    ion-segment { overflow-x: auto; }
    .riga ion-select { flex: 1 1 auto; }
    .chips { display: flex; flex-wrap: wrap; padding: 4px 12px; }
    .chips ion-chip { margin: 2px 4px 2px 0; }
    .durate { padding: 0 12px 6px; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button [defaultHref]="admin() ? '/mese' : '/oggi'" text="" /></ion-buttons>
        <ion-title>{{ titolo() }}</ion-title>
        @if (id() || chiaveCoda()) {
          <ion-buttons slot="end">
            <ion-button color="danger" (click)="elimina()" aria-label="Elimina" data-testid="elimina"><ion-icon slot="icon-only" name="trash-outline" /></ion-button>
          </ion-buttons>
        }
      </ion-toolbar>
      @if (schede() && nuovo()) {
        <ion-toolbar>
          <ion-segment [value]="scheda()" (ionChange)="scheda.set($any($event.detail.value))" [disabled]="!!moduloAssenza()?.inCorso()">
            <ion-segment-button value="attivita" data-testid="scheda-attivita"><ion-label>Attività</ion-label></ion-segment-button>
            <ion-segment-button value="assenza" data-testid="scheda-assenza"><ion-label>Ferie o permessi</ion-label></ion-segment-button>
          </ion-segment>
        </ion-toolbar>
      }
    </ion-header>

    <ion-content>
      @if (mostraPersona()) {
        <ion-list lines="full">
          <ion-item>
            <ion-select label="Persona" interface="popover" [value]="personaSelezionata()" [disabled]="!!lavoro()"
              (ionChange)="scegliPersona($event.detail.value)" data-testid="campo-persona">
              @for (p of persone(); track p.id) { <ion-select-option [value]="p.id">{{ p.nome }}</ion-select-option> }
            </ion-select>
          </ion-item>
        </ion-list>
      } @else if (perConto() && !nuovo()) {
        <ion-list lines="full">
          <ion-item><ion-label>Persona: <span data-testid="persona-intervento">{{ nomePersona() }}</span></ion-label></ion-item>
        </ion-list>
      }
      @if (scheda() === 'assenza') {
        <app-modulo-assenza [data]="giornoAssenza()" [passo]="passo()" [dipendenteId]="perConto()" (esito)="assenzaSalvata($event)" />
      } @else {
      <ion-list lines="full">
        @if (proposta(); as p) {
          <ion-item lines="none"><ion-note data-testid="nota-proposta">Proposta di {{ p.mittente }}: correggi le durate e conferma</ion-note></ion-item>
        }
        @if (collegamento(); as c) {
          <ion-item lines="none">
            @if (clienteId() !== null && clienteId() !== c.clienteId) {
              <ion-note color="warning" data-testid="nota-lavoro">Cliente diverso dal lavoro pianificato: l'intervento non verrà collegato</ion-note>
            } @else {
              <ion-note data-testid="nota-lavoro">{{ lavoro() ? 'Dal lavoro pianificato: controlla e salva' : 'Collegato a un lavoro pianificato' }}</ion-note>
            }
            @if (chiaveCoda() || errore()) {
              <ion-button slot="end" fill="clear" (click)="togliCollegamento()" data-testid="togli-collegamento">Togli il collegamento</ion-button>
            }
          </ion-item>
          @if (indirizzoNonAttivo()) {
            <ion-item lines="none"><ion-note color="warning" data-testid="indirizzo-non-attivo">L'indirizzo del lavoro non è più attivo: controlla quello scelto</ion-note></ion-item>
          }
        }
        @if (chiaveCoda()) {
          <ion-item lines="none">
            <ion-note [color]="erroreCoda() ? 'danger' : 'medium'" data-testid="nota-coda">
              {{ erroreCoda() ? 'Rifiutato dal server: ' + erroreCoda() : 'Non ancora inviato: le modifiche restano sul telefono' }}
            </ion-note>
          </ion-item>
        }
        <ion-item>
          <ion-input label="Data" type="date" [max]="oggi" [value]="data()" (ionInput)="data.set($event.detail.value ?? '')" data-testid="campo-data"
            [helperText]="etichettaData()" [disabled]="!!proposta()" />
        </ion-item>

        <!-- 1. Cliente e indirizzo -->
        <ion-list-header><ion-label>Cliente</ion-label></ion-list-header>
        @if (cliente(); as c) {
          @if (trovatoVicino()) {
            <ion-item lines="none" color="light" data-testid="vicino-a-te">
              <ion-icon slot="start" name="location-outline" color="success" />
              <ion-label><p>Trovato vicino a te</p></ion-label>
            </ion-item>
          }
          <ion-item data-testid="cliente-scelto">
            <ion-label><h2>{{ c.nome }}{{ indirizzo()?.etichetta ? ' · ' + indirizzo()!.etichetta : '' }}</h2></ion-label>
            @if (!proposta()) {
              <ion-button slot="end" fill="clear" (click)="cambiaCliente()" data-testid="cambia-cliente">Cambia</ion-button>
            }
          </ion-item>
          @if (c.indirizzi.length > 1 || azienda.amministratore()) {
            <ion-item>
              <ion-select label="Indirizzo" labelPlacement="stacked" interface="action-sheet" [value]="indirizzoId()" [disabled]="!!proposta()"
                appLookupNuovo="indirizzo" [lookupProprieta]="{ clienteId: c.id }" (scelto)="indirizzoId.set($any($event))" data-testid="campo-indirizzo">
                @for (i of c.indirizzi; track i.id) {
                  <ion-select-option [value]="i.id">{{ i.etichetta ? i.etichetta + ' · ' : '' }}{{ i.indirizzoCompleto }}</ion-select-option>
                }
                @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
              </ion-select>
            </ion-item>
          } @else if (c.indirizzi.length === 1) {
            <ion-item lines="full"><ion-label class="ion-text-wrap"><p data-testid="indirizzo-unico">{{ c.indirizzi[0].indirizzoCompleto }}</p></ion-label></ion-item>
          }
          @if (indirizzo()?.noteAccesso) {
            <ion-item lines="none"><ion-note>{{ indirizzo()!.noteAccesso }}</ion-note></ion-item>
          }
          <!-- 2. Come l'ultima volta -->
          @if (ultimaVisita(); as v) {
            <ion-item lines="none">
              <ion-button fill="outline" (click)="ripetiUltimaVisita()" data-testid="come-ultima-volta">
                <ion-icon slot="start" name="refresh-outline" />Come l'ultima volta ({{ giornoMese(v.data) }})
              </ion-button>
            </ion-item>
          }
          @if (vociTolte()) {
            <ion-item lines="none"><ion-note color="warning" data-testid="voci-tolte">{{ vociTolte() }}</ion-note></ion-item>
          }
        } @else {
          <ion-searchbar placeholder="Cerca cliente" [value]="cerca()" (ionInput)="cerca.set($event.detail.value ?? '')" data-testid="cerca-cliente" />
          @if (!cerca().trim() && recenti().length) {
            @for (r of recenti(); track r.indirizzo.id) {
              <ion-item button (click)="scegliIndirizzo(r.cliente, r.indirizzo)" data-testid="recente">
                <ion-icon slot="start" name="time-outline" color="medium" />
                <ion-label>{{ r.cliente.nome }}{{ r.indirizzo.etichetta ? ' · ' + r.indirizzo.etichetta : '' }}<p>{{ r.indirizzo.indirizzoCompleto }}</p></ion-label>
              </ion-item>
            }
          }
          @for (c of clientiTrovati(); track c.id) {
            <ion-item button (click)="scegliCliente(c)" data-testid="opzione-cliente">
              <ion-label>{{ c.nome }}<p>{{ c.indirizzi[0]?.indirizzoCompleto }}</p></ion-label>
            </ion-item>
          } @empty {
            <ion-item lines="none"><ion-note>Nessun cliente trovato</ion-note></ion-item>
          }
          @if (azienda.amministratore()) {
            <ion-item button (click)="nuovoCliente()" data-testid="nuovo-cliente">
              <ion-icon slot="start" name="add" color="primary" />
              <ion-label color="primary">Nuovo cliente</ion-label>
            </ion-item>
          }
        }

        <!-- 3. Attività -->
        <ion-list-header>
          <ion-label>Attività · {{ durata(minutiTotali()) }}</ion-label>
        </ion-list-header>
        @if (!proposta()) {
          <div class="chips" data-testid="chip-attivita">
            @for (a of chipAttivita(); track a.id) {
              <ion-chip outline (click)="aggiungiAttivita(a.id)" [attr.data-testid]="'chip-attivita-' + a.id">{{ a.nome }}</ion-chip>
            }
            @if (azienda.amministratore()) {
              <ion-chip outline (click)="nuovaAttivita()" data-testid="nuova-attivita"><ion-icon name="add" /><ion-label>Nuova</ion-label></ion-chip>
            }
          </div>
        }
        @for (r of righe(); track $index; let n = $index) {
          <ion-item class="riga" data-testid="riga-attivita">
            <ion-select aria-label="Attività" placeholder="Scegli l'attività" interface="action-sheet" [value]="r.tipoAttivitaId"
              appLookupNuovo="attivita" (scelto)="aggiornaRiga(n, { tipoAttivitaId: $any($event) })" data-testid="campo-attivita">
              @for (a of opzioniAttivita(); track a.id) { <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option> }
              @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
            </ion-select>
            @if (righe().length > 1) {
              <ion-button slot="end" fill="clear" color="medium" (click)="rimuoviRiga(n)" aria-label="Togli attività"><ion-icon slot="icon-only" name="close-circle-outline" /></ion-button>
            }
          </ion-item>
          <ion-item lines="none">
            <div class="stepper" slot="start">
              <ion-button fill="outline" aria-label="Meno" data-testid="meno"
                (pointerdown)="premi(n, -1)" (pointerup)="rilascia()" (pointerleave)="rilascia()" (click)="clic(n, -1)"><ion-icon slot="icon-only" name="remove" /></ion-button>
              <strong data-testid="durata">{{ r.minuti ? durata(r.minuti) : '—' }}</strong>
              <ion-button fill="outline" aria-label="Più" data-testid="piu"
                (pointerdown)="premi(n, 1)" (pointerup)="rilascia()" (pointerleave)="rilascia()" (click)="clic(n, 1)"><ion-icon slot="icon-only" name="add" /></ion-button>
            </div>
            <ion-input aria-label="Dettaglio" placeholder="Dettaglio (facoltativo)" [value]="r.descrizione" maxlength="200"
              (ionInput)="aggiornaRiga(n, { descrizione: $event.detail.value ?? '' })" />
          </ion-item>
          <div class="chips durate" [id]="'durate-' + n" data-testid="chip-durate">
            @for (m of durateRapide; track m) {
              <ion-chip [outline]="r.minuti !== m" [color]="r.minuti === m ? 'primary' : ''" (click)="aggiornaRiga(n, { minuti: m })"
                [attr.data-testid]="'durata-' + m">{{ etichettaDurata(m) }}</ion-chip>
            }
          </div>
        }
        @if (!proposta()) {
          <ion-item lines="none">
            <ion-button fill="clear" (click)="aggiungiRiga()" data-testid="aggiungi-attivita"><ion-icon slot="start" name="add" />Aggiungi attività</ion-button>
          </ion-item>
        }
        <ion-item lines="none"><ion-note>Tieni premuto − o + per una variazione di un'ora</ion-note></ion-item>

        @if (!proposta()) {
          <!-- 4. Attrezzature e materiali -->
          <ion-list-header><ion-label>Attrezzature e materiali</ion-label></ion-list-header>
          @if (chipAttrezzature().length || azienda.amministratore()) {
            <div class="chips" data-testid="chip-attrezzature">
              @for (a of chipAttrezzature(); track a.id) {
                <ion-chip outline (click)="aggiungiAttrezzatura(a.id)" [attr.data-testid]="'chip-attrezzatura-' + a.id">{{ a.nome }}</ion-chip>
              }
              @if (azienda.amministratore()) {
                <ion-chip outline (click)="nuovaAttrezzatura()" data-testid="nuova-attrezzatura"><ion-icon name="add" /><ion-label>Nuova</ion-label></ion-chip>
              }
            </div>
          }
          @for (u of utilizzi(); track u.attrezzaturaId; let n = $index) {
            <ion-item data-testid="riga-attrezzatura">
              <ion-input [label]="nomeAttrezzatura(u.attrezzaturaId) + ' (' + unita(u.attrezzaturaId) + ')'" labelPlacement="stacked"
                type="number" inputmode="decimal" min="0" step="0.5" [value]="quantita(u)" data-testid="campo-quantita"
                (ionInput)="aggiornaQuantita(n, $event.detail.value)" />
              <ion-button slot="end" fill="clear" color="medium" (click)="rimuoviUtilizzo(n)" aria-label="Togli"><ion-icon slot="icon-only" name="close-circle-outline" /></ion-button>
            </ion-item>
          }
          @if (attrezzatureDisponibili().length || azienda.amministratore()) {
            <ion-item>
              <ion-select #aggiungi label="Aggiungi" placeholder="Attrezzatura o materiale" interface="action-sheet" [value]="null"
                appLookupNuovo="attrezzatura" (scelto)="aggiungiUtilizzo($any($event)); aggiungi.value = null" data-testid="aggiungi-attrezzatura">
                @for (a of attrezzatureDisponibili(); track a.id) { <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option> }
                @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
              </ion-select>
            </ion-item>
          }

          <!-- 5. Mezzo e colleghi -->
          <ion-list-header><ion-label>Mezzo</ion-label></ion-list-header>
          <ion-item lines="full">
            <ion-segment [value]="mezzo()" (ionChange)="cambiaMezzo($event)" scrollable data-testid="campo-mezzo">
              @for (m of opzioniMezzi(); track m.id) {
                <ion-segment-button [value]="'m' + m.id" [attr.data-testid]="'mezzo-' + m.id"><ion-label>{{ m.nome }}</ion-label></ion-segment-button>
              }
              @if (azienda.amministratore()) {
                <ion-segment-button value="nuovo" aria-label="Nuovo mezzo" data-testid="nuovo-mezzo"><ion-icon name="add" /></ion-segment-button>
              }
              <ion-segment-button value="nessuno" data-testid="mezzo-nessuno"><ion-label>Nessuno (con un collega)</ion-label></ion-segment-button>
            </ion-segment>
          </ion-item>
          @if (!admin() && !perConto() && colleghi().length) {
            <ion-list-header><ion-label>Con me c'erano…</ion-label></ion-list-header>
            <div class="chips" data-testid="chip-colleghi">
              @for (c of colleghi(); track c.id) {
                <ion-chip [outline]="!colleghiIds().includes(c.id)" [color]="colleghiIds().includes(c.id) ? 'primary' : ''"
                  (click)="cambiaCollega(c.id)" [attr.data-testid]="'collega-' + c.id">{{ c.nome }} {{ c.cognome }}</ion-chip>
              }
            </div>
            @if (colleghiIds().length) {
              <ion-item lines="none"><ion-note>Riceveranno una proposta da confermare, senza mezzo né attrezzature</ion-note></ion-item>
            }
          }
        }
      </ion-list>

      @if (!proposta()) {
        <!-- 6. Altro -->
        <ion-accordion-group [value]="altroAperto ? 'altro' : null">
          <ion-accordion value="altro">
            <ion-item slot="header" data-testid="sezione-altro"><ion-label>Altro</ion-label></ion-item>
            <ion-list slot="content" lines="full">
              <ion-item>
                <ion-textarea label="Note" labelPlacement="floating" [autoGrow]="true" maxlength="1000" [value]="note()"
                  (ionInput)="note.set($event.detail.value ?? '')" data-testid="campo-note" />
              </ion-item>
              <ion-item>
                <ion-input label="Km manuali (deviazioni, più giri)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.1"
                  [value]="kmManuali()" (ionInput)="kmManuali.set($event.detail.value ?? '')" data-testid="campo-km"
                  helperText="Lascia vuoto per usare la distanza dell'indirizzo" />
              </ion-item>
            </ion-list>
          </ion-accordion>
        </ion-accordion-group>
      }

      @if (errore()) {
        <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text>
      }
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar>
        @if (scheda() === 'assenza') {
          <ion-button expand="block" class="ion-padding-horizontal" (click)="moduloAssenza()?.salva()" [disabled]="!!moduloAssenza()?.inCorso()"
            data-testid="salva-assenza">Salva</ion-button>
        } @else {
          <ion-button expand="block" class="ion-padding-horizontal" (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva">
            {{ proposta() ? 'Conferma' : 'Salva' }}
          </ion-button>
        }
      </ion-toolbar>
    </ion-footer>`,
})
export class InterventoPage implements ViewWillEnter {
  private readonly api = inject(InterventiService);
  private readonly adminApi = inject(AdminInterventiService);
  private readonly proposteApi = inject(ProposteService);
  private readonly agenda = inject(AgendaService);
  private readonly notifiche = inject(NotificheService);
  private readonly cataloghiSrv = inject(CataloghiService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly posizioneSrv = inject(PosizioneService);
  private readonly bozzaSrv = inject(BozzaInterventoService);
  private readonly coda = inject(CodaService);
  private readonly connessione = inject(ConnessioneService);
  private readonly route = inject(ActivatedRoute);
  private readonly nav = inject(NavController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly creazione = inject(CreazioneInLineaService);
  private readonly personeSrv = inject(PersoneService);
  /** Il ruolo, non la rotta (`admin`): solo l'Amministratore crea anagrafiche dai campi di scelta. */
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;

  readonly oggi = oggiIso();
  readonly durata = durata;
  readonly durateRapide = DURATE_RAPIDE;
  readonly etichettaDurata = etichettaDurata;
  readonly giornoMese = giornoMese;
  readonly id = signal<number | null>(null);
  /** Modifica dall'area amministrativa: API con gli interventi di tutti, ritorno all'elenco del mese. */
  readonly admin = signal(false);
  /** Altra persona per cui l'Amministratore registra (`?dipendente=`); null = sé stesso. */
  readonly perConto = signal<number | null>(null);
  /** Persone selezionabili dall'Amministratore: sé stesso per primo. */
  readonly persone = signal<PersonaScelta[]>([]);
  readonly nomePersona = computed(() => this.persone().find((p) => p.id === this.perConto())?.nome ?? '');
  /** Proposta di un collega da confermare con modifiche. */
  readonly proposta = signal<Proposta | null>(null);
  /** Intervento ancora nella coda del dispositivo (`?coda=<chiave>`): si modifica o si scarta solo sul telefono. */
  readonly chiaveCoda = signal<string | null>(null);
  /** Messaggio del server se l'intervento in coda è stato rifiutato ("Da correggere"). */
  readonly erroreCoda = signal<string | null>(null);
  /** Lavoro pianificato da cui si registra (`?lavoro=<id>`). */
  readonly lavoro = signal<AgendaVoce | null>(null);
  /** Collegamento da inviare con il nuovo intervento (anche quando torna dalla coda): vale solo per quel cliente. */
  readonly collegamento = signal<{ lavoroId: number; clienteId: number } | null>(null);
  readonly indirizzoNonAttivo = signal(false);
  readonly data = signal(oggiIso());
  /** Aperto dal "+" di Oggi: si può passare a ferie e permessi. */
  readonly schede = signal(false);
  readonly scheda = signal<'attivita' | 'assenza'>('attivita');
  /** La giornata di Oggi da cui si arriva: non segue la data dell'intervento, che si può cambiare. */
  readonly giornoAssenza = signal(oggiIso());
  readonly moduloAssenza = viewChild(ModuloAssenza);
  readonly clienteId = signal<number | null>(null);
  readonly indirizzoId = signal<number | null>(null);
  readonly cerca = signal('');
  readonly righe = signal<Riga[]>([]);
  readonly utilizzi = signal<Utilizzo[]>([]);
  /** `m<id>` oppure `nessuno`; vuoto finché non si sceglie. */
  readonly mezzo = signal('');
  readonly note = signal('');
  readonly kmManuali = signal<string | number>('');
  readonly colleghiIds = signal<number[]>([]);
  altroAperto = false;
  readonly errore = signal('');
  readonly inCorso = signal(false);
  /** Intervento in modifica: le sue anagrafiche restano selezionabili anche se nel frattempo disattivate. */
  private readonly originale = signal<Intervento | null>(null);

  readonly suggerimenti = signal<Suggerimenti | null>(null);
  /** Indirizzo proposto dalla posizione del telefono (mai inviata né salvata). */
  readonly vicino = signal<IndirizzoVicino | null>(null);
  readonly ultimaVisita = signal<Intervento | null>(null);
  readonly vociTolte = signal('');
  /** La riga proposta all'apertura non è ancora stata toccata: il primo chip attività la sostituisce. */
  private rigaIniziale = false;

  /** Nuovo intervento dell'utente (non modifica, non area amministrativa, non proposta). */
  readonly nuovo = computed(() => !this.id() && !this.admin() && !this.proposta() && !this.chiaveCoda());
  /** Il campo "Persona" c'è solo per l'Amministratore, in creazione dalla scheda Oggi. */
  readonly mostraPersona = computed(() => this.azienda.amministratore() && !this.admin() && this.nuovo() && this.persone().length > 0);
  readonly personaSelezionata = computed(() => this.perConto() ?? this.azienda.corrente()?.dipendenteId ?? null);
  readonly titolo = computed(() => this.scheda() === 'assenza' ? 'Nuova assenza'
    : this.proposta() ? 'Conferma proposta'
    : this.chiaveCoda() ? (this.erroreCoda() ? 'Da correggere' : 'Da inviare')
      : this.id() ? (this.admin() ? 'Correggi intervento' : 'Intervento') : 'Nuovo intervento');

  readonly cataloghi = this.cataloghiSrv.cataloghi;
  readonly passo = computed(() => this.cataloghi()?.passoMinuti ?? 15);
  readonly etichettaData = computed(() => (this.data() ? etichettaGiorno(this.data()) : ''));
  readonly colleghi = computed(() => this.cataloghi()?.colleghi ?? []);

  readonly clienti = computed<ClienteOperatore[]>(() => {
    const elenco = this.clientiSrv.clienti() ?? [];
    const o = this.originale() ?? this.proposta() ?? this.lavoro();
    if (!o || elenco.some((c) => c.id === o.clienteId)) return elenco;
    return [...elenco, {
      id: o.clienteId, nome: o.clienteNome,
      indirizzi: [{ id: o.indirizzoClienteId, etichetta: o.indirizzoEtichetta, indirizzoCompleto: o.indirizzo, latitudine: null, longitudine: null, noteAccesso: null, predefinito: true }],
    }];
  });
  readonly cliente = computed(() => this.clienti().find((c) => c.id === this.clienteId()) ?? null);
  readonly indirizzo = computed(() => this.cliente()?.indirizzi.find((i) => i.id === this.indirizzoId()) ?? null);
  readonly trovatoVicino = computed(() => this.vicino()?.indirizzo.id === this.indirizzoId() && this.indirizzoId() !== null);
  readonly clientiTrovati = computed(() => {
    const q = normalizza(this.cerca());
    return this.clienti().filter((c) => !q || normalizza(c.nome).includes(q)).slice(0, 30);
  });
  /** Ultimi indirizzi del dipendente ancora nella cache dei clienti attivi. */
  readonly recenti = computed(() => (this.suggerimenti()?.indirizziRecenti ?? []).flatMap((r) => {
    const cliente = this.clienti().find((c) => c.id === r.clienteId);
    const indirizzo = cliente?.indirizzi.find((i) => i.id === r.indirizzoClienteId);
    return cliente && indirizzo ? [{ cliente, indirizzo }] : [];
  }));

  readonly opzioniAttivita = computed(() => {
    const elenco = [...(this.cataloghi()?.attivita ?? [])];
    for (const r of [...(this.originale()?.attivita ?? []), ...(this.proposta()?.attivita ?? [])])
      if (!elenco.some((a) => a.id === r.tipoAttivitaId)) elenco.push({ id: r.tipoAttivitaId, nome: r.nome });
    return elenco;
  });
  readonly chipAttivita = computed(() => chip(this.cataloghi()?.attivita ?? [], this.suggerimenti()?.attivitaFrequenti ?? []));
  private readonly opzioniAttrezzature = computed(() => {
    const elenco = [...(this.cataloghi()?.attrezzature ?? [])];
    for (const u of this.originale()?.attrezzature ?? [])
      if (!elenco.some((a) => a.id === u.attrezzaturaId))
        elenco.push({ id: u.attrezzaturaId, nome: u.nome, unitaMisura: u.unitaMisura, tipoCosto: u.unitaMisura === 'h' ? 'Orario' : 'Unitario' });
    return elenco;
  });
  readonly attrezzatureDisponibili = computed(() =>
    this.opzioniAttrezzature().filter((a) => !this.utilizzi().some((u) => u.attrezzaturaId === a.id)));
  readonly chipAttrezzature = computed(() =>
    chip(this.cataloghi()?.attrezzature ?? [], this.suggerimenti()?.attrezzatureFrequenti ?? [])
      .filter((a) => !this.utilizzi().some((u) => u.attrezzaturaId === a.id)));
  readonly opzioniMezzi = computed(() => {
    const elenco = [...(this.cataloghi()?.mezzi ?? [])];
    const o = this.originale();
    if (o?.mezzoId && !elenco.some((m) => m.id === o.mezzoId)) elenco.push({ id: o.mezzoId, nome: o.mezzoNome ?? 'Mezzo', targa: null });
    return elenco;
  });

  readonly minutiTotali = computed(() => this.righe().reduce((s, r) => s + r.minuti, 0));
  /** Quantità proposta per le attrezzature orarie: le ore totali delle attività. */
  private readonly oreTotali = computed(() => Math.round((this.minutiTotali() / 60) * 100) / 100);

  readonly valido = computed(() =>
    !!this.data() && this.data() <= this.oggi
    && this.clienteId() !== null && this.indirizzoId() !== null
    && this.righe().length > 0 && this.righe().every((r) => r.tipoAttivitaId !== null && r.minuti > 0)
    && this.utilizzi().every((u) => (this.quantita(u) ?? 0) > 0)
    && this.mezzo() !== '');

  // --- Bozza ---

  private readonly statoBozza = computed<BozzaIntervento>(() => ({
    data: this.data(), clienteId: this.clienteId(), indirizzoId: this.indirizzoId(), righe: this.righe(),
    utilizzi: this.utilizzi(), mezzo: this.mezzo(), note: this.note(), kmManuali: this.kmManuali(), colleghiIds: this.colleghiIds(),
    ...(this.perConto() ? { dipendenteId: this.perConto() } : {}),
  }));
  /** La bozza si scrive solo dopo la scelta Riprendi/Scarta e solo se l'utente ha cambiato qualcosa. */
  private readonly bozzaAttiva = signal(false);
  /** Stato del modulo come l'ha preparato l'app (proposte automatiche comprese): non è una bozza. */
  private iniziale = '';

  private timer?: ReturnType<typeof setTimeout>;
  private pressioneLunga = false;

  constructor() {
    addIcons({ add, remove, closeCircleOutline, trashOutline, locationOutline, refreshOutline, timeOutline });

    effect(() => {
      const stato = this.statoBozza();
      if (!this.bozzaAttiva()) return;
      if (JSON.stringify(stato) !== this.iniziale) this.bozzaSrv.salva(stato);
    });

    // "Come l'ultima volta": l'ultima visita del dipendente nell'indirizzo scelto.
    effect(() => {
      const indirizzo = this.indirizzoId();
      const nuovo = this.nuovo();
      untracked(() => {
        this.ultimaVisita.set(null);
        this.vociTolte.set('');
        if (nuovo && indirizzo !== null) void this.cercaUltimaVisita(indirizzo);
      });
    });
  }

  async ionViewWillEnter() {
    this.reimposta();
    this.admin.set(this.route.snapshot.data['admin'] === true);
    this.schede.set(this.route.snapshot.data['schede'] === true);
    const param = this.route.snapshot.paramMap.get('id');
    const id = param && param !== 'nuovo' ? Number(param) : null;
    this.id.set(id);
    const q = this.route.snapshot.queryParamMap;
    const data = q.get('data');
    if (!id && data && data <= this.oggi) this.data.set(data);
    this.giornoAssenza.set(this.data());
    const propostaId = Number(q.get('proposta') ?? 0);
    const chiave = !id && !this.admin() ? q.get('coda') : null;
    const lavoroId = !id && !this.admin() ? Number(q.get('lavoro') ?? 0) : 0;
    this.chiaveCoda.set(chiave);

    try {
      await Promise.all([this.cataloghiSrv.carica(), this.clientiSrv.carica(), this.caricaPersone()]);
      // L'altra persona conta solo per l'Amministratore, solo se è una persona del filtro e non dalla rotta del Mese.
      if (!this.admin()) this.perConto.set(this.personaValida(q.get('dipendente')));
      if (id) this.applica(this.admin() ? await this.adminApi.leggi(id) : this.perConto() ? daAdmin(await this.adminApi.leggi(id)) : await this.api.leggi(id));
      else if (chiave) await this.applicaCoda(chiave);
      else if (propostaId) await this.applicaProposta(propostaId);
      else if (lavoroId) await this.applicaLavoro(lavoroId);
      else await this.preparaNuovo();
    } catch (e) {
      this.errore.set(messaggio(e));
    }
  }

  private async caricaPersone() {
    try {
      this.persone.set(this.azienda.amministratore() ? await this.personeSrv.elenco() : []);
    } catch {
      this.persone.set([]);
    }
  }

  private personaValida(param: string | null): number | null {
    const id = Number(param);
    if (!param || !Number.isInteger(id) || id === this.azienda.corrente()?.dipendenteId) return null;
    return this.persone().some((p) => p.id === id) ? id : null;
  }

  /** Cambia la persona del campo "Persona"; sé stesso = registrazione personale. */
  scegliPersona(id: number) {
    this.perConto.set(id === this.azienda.corrente()?.dipendenteId ? null : id);
  }

  private reimposta() {
    this.bozzaAttiva.set(false);
    this.perConto.set(null);
    this.originale.set(null);
    this.proposta.set(null);
    this.lavoro.set(null);
    this.collegamento.set(null);
    this.indirizzoNonAttivo.set(false);
    this.chiaveCoda.set(null);
    this.erroreCoda.set(null);
    this.data.set(this.oggi);
    this.scheda.set('attivita');
    this.clienteId.set(null);
    this.indirizzoId.set(null);
    this.cerca.set('');
    this.righe.set([]);
    this.utilizzi.set([]);
    this.mezzo.set('');
    this.note.set('');
    this.kmManuali.set('');
    this.colleghiIds.set([]);
    this.altroAperto = false;
    this.errore.set('');
    this.vicino.set(null);
    this.ultimaVisita.set(null);
    this.vociTolte.set('');
    this.rigaIniziale = false;
  }

  /**
   * Nuovo intervento: riga e mezzo proposti, suggerimenti personali, poi la bozza (se c'è) oppure il cliente vicino.
   * La posizione si legge solo per la data di oggi.
   */
  private async preparaNuovo() {
    this.proponi();
    await this.caricaSuggerimenti();
    this.iniziale = JSON.stringify(this.statoBozza());

    const bozza = await this.bozzaSrv.leggi();
    if (bozza && (await this.chiediRipresa())) {
      this.applicaBozza(bozza);
      this.iniziale = JSON.stringify(this.statoBozza());
    } else {
      if (bozza) await this.bozzaSrv.scarta();
      if (this.data() === this.oggi) void this.proponiVicino();
    }
    this.bozzaAttiva.set(true);
  }

  private async caricaSuggerimenti() {
    try {
      this.suggerimenti.set(await this.api.suggerimenti());
      this.proponiMezzoDaStorico();
    } catch {
      this.suggerimenti.set(null); // offline: si lavora senza suggerimenti
    }
  }

  /**
   * Lavoro pianificato (dall'agenda, anche senza rete): cliente, indirizzo, attività e durate previste; senza durata
   * resta da inserire. Le attività nel frattempo disattivate si omettono.
   */
  private async applicaLavoro(id: number) {
    const persona = this.perConto();
    const voci = persona ? await this.agenda.elencoDi(persona, this.data(), this.data()) : (await this.agenda.elenco(this.data())).voci;
    const v = voci.find((x) => x.lavoroId === id);
    if (!v) throw new Error('Lavoro pianificato non più disponibile');
    this.proponi();
    this.lavoro.set(v);
    this.collegamento.set({ lavoroId: id, clienteId: v.clienteId });
    this.clienteId.set(v.clienteId);
    this.indirizzoId.set(v.indirizzoClienteId);
    const attivo = this.clientiSrv.clienti()?.find((c) => c.id === v.clienteId);
    if (attivo && !attivo.indirizzi.some((i) => i.id === v.indirizzoClienteId)) {
      this.scegliCliente(attivo);
      this.indirizzoNonAttivo.set(true);
    }
    const disponibili = v.attivita.filter((a) => this.cataloghi()?.attivita.some((c) => c.id === a.tipoAttivitaId));
    if (disponibili.length) {
      this.righe.set(disponibili.map((a) => ({ tipoAttivitaId: a.tipoAttivitaId, minuti: a.minuti ?? 0, descrizione: a.descrizione ?? '' })));
      this.rigaIniziale = false;
    }
    const tolte = v.attivita.length - disponibili.length;
    await this.caricaSuggerimenti();
    // Dopo i suggerimenti: l'effetto sull'indirizzo azzera l'avviso quando l'indirizzo cambia.
    this.vociTolte.set(tolte === 0 ? '' : tolte === 1 ? '1 attività non più disponibile è stata tolta'
      : `${tolte} attività non più disponibili sono state tolte`);
  }

  /** Una riga di attività e l'ultimo mezzo usato su questo dispositivo. */
  private proponi() {
    this.righe.set([{ tipoAttivitaId: this.cataloghi()?.attivita[0]?.id ?? null, minuti: Math.max(MINUTI_INIZIALI, this.passo()), descrizione: '' }]);
    this.rigaIniziale = true;
    const mezzi = this.cataloghi()?.mezzi ?? [];
    const ultimo = this.api.ultimoMezzo();
    if (ultimo === null || mezzi.length === 0) this.mezzo.set(NESSUNO);
    else if (ultimo !== undefined && mezzi.some((m) => m.id === ultimo)) this.mezzo.set('m' + ultimo);
  }

  /** Nessun mezzo ricordato sul dispositivo: l'ultimo usato secondo lo storico del dipendente. */
  private proponiMezzoDaStorico() {
    const id = this.suggerimenti()?.ultimoMezzoId;
    if (this.mezzo() === '' && id && this.cataloghi()?.mezzi.some((m) => m.id === id)) this.mezzo.set('m' + id);
  }

  private async proponiVicino() {
    const v = await this.posizioneSrv.vicino(this.clientiSrv.clienti() ?? []);
    // Nel frattempo l'utente può aver già scelto, o essere uscito dal modulo.
    if (!v || !this.bozzaAttiva() || this.clienteId() !== null || this.data() !== this.oggi) return;
    const intatto = JSON.stringify(this.statoBozza()) === this.iniziale;
    this.vicino.set(v);
    this.scegliIndirizzo(v.cliente, v.indirizzo);
    if (intatto) this.iniziale = JSON.stringify(this.statoBozza());
  }

  private async chiediRipresa(): Promise<boolean> {
    const a = await this.alert.create({
      header: 'Riprendere l\'intervento non salvato?',
      backdropDismiss: false,
      buttons: [{ text: 'Scarta', role: 'cancel' }, { text: 'Riprendi', role: 'confirm' }],
    });
    await a.present();
    return (await a.onDidDismiss()).role === 'confirm';
  }

  private applicaBozza(b: BozzaIntervento) {
    if (b.data && b.data <= this.oggi) this.data.set(b.data);
    this.clienteId.set(b.clienteId);
    this.indirizzoId.set(b.indirizzoId);
    this.righe.set(b.righe ?? []);
    this.utilizzi.set(b.utilizzi ?? []);
    this.mezzo.set(b.mezzo ?? '');
    this.note.set(b.note ?? '');
    this.kmManuali.set(b.kmManuali ?? '');
    this.colleghiIds.set(b.colleghiIds ?? []);
    this.perConto.set(this.personaValida(b.dipendenteId ? String(b.dipendenteId) : null));
    this.altroAperto = !!b.note || (b.kmManuali !== '' && b.kmManuali !== null);
    this.rigaIniziale = false;
  }

  private applica(i: Intervento) {
    this.originale.set(i);
    this.data.set(i.data);
    this.clienteId.set(i.clienteId);
    this.indirizzoId.set(i.indirizzoClienteId);
    this.righe.set(i.attivita.map((r) => ({ tipoAttivitaId: r.tipoAttivitaId, minuti: r.minuti, descrizione: r.descrizione ?? '' })));
    this.utilizzi.set(i.attrezzature.map((u) => ({ attrezzaturaId: u.attrezzaturaId, quantita: u.quantita, auto: false })));
    this.mezzo.set(i.mezzoId === null ? NESSUNO : 'm' + i.mezzoId);
    this.note.set(i.note ?? '');
    this.kmManuali.set(i.kmManuali ?? '');
    this.colleghiIds.set(i.colleghiIds ?? []);
    this.altroAperto = !!i.note || i.kmManuali !== null;
  }

  /** Intervento in coda: il modulo riparte dalla richiesta salvata sul dispositivo. */
  private async applicaCoda(chiave: string) {
    const e = await this.coda.leggi(chiave);
    if (!e) throw new Error('Intervento non più in coda: potrebbe essere già stato inviato');
    const p = e.payload;
    this.collegamento.set(p.lavoroPianificatoId ? { lavoroId: p.lavoroPianificatoId, clienteId: p.clienteId } : null);
    this.erroreCoda.set(e.stato === 'DaCorreggere' ? e.errore : null);
    this.data.set(p.data);
    this.clienteId.set(p.clienteId);
    this.indirizzoId.set(p.indirizzoClienteId);
    this.righe.set(p.attivita.map((r) => ({ tipoAttivitaId: r.tipoAttivitaId, minuti: r.minuti, descrizione: r.descrizione ?? '' })));
    this.utilizzi.set(p.attrezzature.map((u) => ({ attrezzaturaId: u.attrezzaturaId, quantita: u.quantita, auto: false })));
    this.mezzo.set(p.mezzoId === null ? NESSUNO : 'm' + p.mezzoId);
    this.note.set(p.note ?? '');
    this.kmManuali.set(p.kmManuali ?? '');
    this.colleghiIds.set(p.colleghiIds ?? []);
    this.altroAperto = !!p.note || p.kmManuali !== null;
  }

  /** Proposta di un collega: stesso cliente e attività; si correggono solo le durate (niente mezzo né attrezzature). */
  private async applicaProposta(id: number) {
    const p = (await this.proposteApi.elenco(this.data())).find((x) => x.id === id)
      ?? (await this.proposteApi.elenco()).find((x) => x.id === id);
    if (!p) throw new Error('Proposta non più disponibile');
    this.proposta.set(p);
    this.data.set(p.data);
    this.clienteId.set(p.clienteId);
    this.indirizzoId.set(p.indirizzoClienteId);
    this.righe.set(p.attivita.map((r) => ({ tipoAttivitaId: r.tipoAttivitaId, minuti: r.minuti, descrizione: r.descrizione ?? '' })));
    this.mezzo.set(NESSUNO);
  }

  // --- Cliente e indirizzo ---

  scegliCliente(c: ClienteOperatore) {
    this.clienteId.set(c.id);
    const predefinito = c.indirizzi.find((i) => i.predefinito) ?? (c.indirizzi.length === 1 ? c.indirizzi[0] : null);
    this.indirizzoId.set(predefinito?.id ?? null);
  }

  scegliIndirizzo(c: ClienteOperatore, i: IndirizzoOperatore) {
    this.clienteId.set(c.id);
    this.indirizzoId.set(i.id);
  }

  async nuovoCliente(): Promise<void> {
    const c = await this.creazione.crea('cliente', { nomeIniziale: this.cerca().trim() });
    if (c) this.scegliCliente(c);
  }

  cambiaCliente() {
    this.clienteId.set(null);
    this.indirizzoId.set(null);
    this.cerca.set('');
  }

  private async cercaUltimaVisita(indirizzoId: number) {
    try {
      const v = await this.api.ultimaVisita(indirizzoId);
      if (this.indirizzoId() === indirizzoId && this.nuovo()) this.ultimaVisita.set(v);
    } catch {
      /* offline: niente "Come l'ultima volta" */
    }
  }

  /** Precompila attività, durate, attrezzature e mezzo dell'ultima visita, senza salvare; omette le voci disattivate. */
  ripetiUltimaVisita() {
    const v = this.ultimaVisita();
    const cat = this.cataloghi();
    if (!v || !cat) return;
    let tolte = 0;
    const righe: Riga[] = [];
    for (const r of v.attivita) {
      if (cat.attivita.some((a) => a.id === r.tipoAttivitaId)) righe.push({ tipoAttivitaId: r.tipoAttivitaId, minuti: r.minuti, descrizione: r.descrizione ?? '' });
      else tolte++;
    }
    const utilizzi: Utilizzo[] = [];
    for (const u of v.attrezzature) {
      if (cat.attrezzature.some((a) => a.id === u.attrezzaturaId)) utilizzi.push({ attrezzaturaId: u.attrezzaturaId, quantita: u.quantita, auto: false });
      else tolte++;
    }
    if (v.mezzoId === null) this.mezzo.set(NESSUNO);
    else if (cat.mezzi.some((m) => m.id === v.mezzoId)) this.mezzo.set('m' + v.mezzoId);
    else tolte++;
    this.righe.set(righe);
    this.utilizzi.set(utilizzi);
    this.rigaIniziale = false;
    this.vociTolte.set(tolte === 0 ? '' : tolte === 1 ? '1 voce non più disponibile è stata tolta'
      : `${tolte} voci non più disponibili sono state tolte`);
  }

  // --- Attività ---

  aggiornaRiga(n: number, modifica: Partial<Riga>) {
    this.rigaIniziale = false;
    this.righe.update((r) => r.map((x, i) => (i === n ? { ...x, ...modifica } : x)));
  }

  aggiungiRiga() {
    this.rigaIniziale = false;
    this.righe.update((r) => [...r, { tipoAttivitaId: null, minuti: Math.max(MINUTI_INIZIALI, this.passo()), descrizione: '' }]);
  }

  /** Chip attività: una riga con la durata da scegliere (sostituisce la riga proposta se non ancora toccata). */
  aggiungiAttivita(tipoAttivitaId: number) {
    const riga: Riga = { tipoAttivitaId, minuti: 0, descrizione: '' };
    this.righe.update((r) => (this.rigaIniziale && r.length === 1 ? [riga] : [...r, riga]));
    this.rigaIniziale = false;
    const n = this.righe().length - 1;
    setTimeout(() => document.getElementById(`durate-${n}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' }));
  }

  async nuovaAttivita(): Promise<void> {
    const a = await this.creazione.crea('attivita');
    if (a) this.aggiungiAttivita(a.id);
  }

  rimuoviRiga(n: number) {
    this.rigaIniziale = false;
    this.righe.update((r) => r.filter((_, i) => i !== n));
  }

  /** Variazione della durata, mai sotto un passo. */
  varia(n: number, minuti: number) {
    const passo = this.passo();
    this.aggiornaRiga(n, { minuti: Math.max(passo, this.righe()[n].minuti + minuti) });
  }

  /** Tocco lungo: ± 1 ora; il click che segue il rilascio non deve aggiungere anche un passo. */
  premi(n: number, verso: 1 | -1) {
    this.pressioneLunga = false;
    clearTimeout(this.timer);
    this.timer = setTimeout(() => {
      this.pressioneLunga = true;
      this.varia(n, verso * 60);
    }, PRESSIONE_LUNGA_MS);
  }

  rilascia() { clearTimeout(this.timer); }

  clic(n: number, verso: 1 | -1) {
    if (this.pressioneLunga) {
      this.pressioneLunga = false;
      return;
    }
    this.varia(n, verso * this.passo());
  }

  // --- Attrezzature ---

  private attrezzatura(id: number) { return this.opzioniAttrezzature().find((a) => a.id === id); }
  nomeAttrezzatura(id: number) { return this.attrezzatura(id)?.nome ?? ''; }
  unita(id: number) { return this.attrezzatura(id)?.unitaMisura ?? ''; }

  quantita(u: Utilizzo): number | null { return u.auto ? this.oreTotali() : u.quantita; }

  aggiungiAttrezzatura(id: number) {
    if (this.utilizzi().some((u) => u.attrezzaturaId === id)) return;
    const orario = this.attrezzatura(id)?.tipoCosto === 'Orario';
    this.utilizzi.update((u) => [...u, { attrezzaturaId: id, quantita: orario ? null : 1, auto: orario }]);
  }

  /** Dal campo "Aggiungi", che poi torna vuoto, pronto per la prossima aggiunta. */
  aggiungiUtilizzo(id: number | null): void {
    if (id !== null) this.aggiungiAttrezzatura(id);
  }

  async nuovaAttrezzatura(): Promise<void> {
    const a = await this.creazione.crea('attrezzatura');
    if (a) this.aggiungiAttrezzatura(a.id);
  }

  // --- Mezzo ---

  async cambiaMezzo(ev: CustomEvent): Promise<void> {
    const scelto = String(ev.detail.value);
    if (scelto !== 'nuovo') {
      this.mezzo.set(scelto);
      return;
    }
    // Il "+" non è una scelta: il segment torna dov'era finché il nuovo mezzo non è salvato. Si aspetta la fine del
    // click perché, dopo `ionChange`, Ionic riscrive `value` con il pulsante toccato.
    const segment = ev.target as HTMLIonSegmentElement;
    await new Promise((fine) => setTimeout(fine));
    segment.value = this.mezzo();
    const m = await this.creazione.crea('mezzo');
    if (m) this.mezzo.set('m' + m.id);
  }

  aggiornaQuantita(n: number, v: string | number | null | undefined) {
    const q = v === '' || v === null || v === undefined ? null : Number(String(v).replace(',', '.'));
    this.utilizzi.update((u) => u.map((x, i) => (i === n ? { ...x, quantita: Number.isNaN(q) ? null : q, auto: false } : x)));
  }

  rimuoviUtilizzo(n: number) { this.utilizzi.update((u) => u.filter((_, i) => i !== n)); }

  // --- Colleghi ---

  cambiaCollega(id: number) {
    this.colleghiIds.update((c) => (c.includes(id) ? c.filter((x) => x !== id) : [...c, id]));
  }

  // --- Salvataggio ed eliminazione ---

  private richiesta(): InterventoInput {
    const km = this.kmManuali();
    return {
      data: this.data(),
      clienteId: this.clienteId()!,
      indirizzoClienteId: this.indirizzoId()!,
      mezzoId: this.mezzo() === NESSUNO ? null : Number(this.mezzo().slice(1)),
      kmManuali: km === '' || km === null ? null : Number(String(km).replace(',', '.')),
      note: this.note().trim() || null,
      attivita: this.righeRichiesta(),
      attrezzature: this.utilizzi().map((u) => ({ attrezzaturaId: u.attrezzaturaId, quantita: this.quantita(u)! })),
      // L'amministratore che corregge non tocca le proposte del dipendente.
      ...(this.admin() || this.perConto() ? {} : { colleghiIds: this.colleghiIds() }),
      ...this.richiestaCollegamento(),
    };
  }

  private richiestaCollegamento() {
    const c = this.collegamento();
    return c && c.clienteId === this.clienteId() ? { lavoroPianificatoId: c.lavoroId } : {};
  }

  /** L'intervento diventa un intervento normale: serve quando il lavoro non è più collegabile. */
  togliCollegamento() {
    this.collegamento.set(null);
    this.errore.set('');
  }

  private righeRichiesta() {
    return this.righe().map((r) => ({ tipoAttivitaId: r.tipoAttivitaId!, minuti: r.minuti, descrizione: r.descrizione.trim() || null }));
  }

  async salva() {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const id = this.id();
      const p = this.proposta();
      const chiave = this.chiaveCoda();
      if (chiave) {
        await this.coda.modifica(chiave, this.richiesta());
        await this.avvisa('Modifica salvata sul telefono, verrà inviata appena c\'è rete', 'medium');
        await this.indietro(this.data());
        return;
      }
      const salvato = p ? await this.proposteApi.conferma(p.id, this.righeRichiesta())
        : id && (this.admin() || this.perConto()) ? await this.adminApi.modifica(id, this.richiesta())
          : id ? await this.api.modifica(id, this.richiesta()) : await this.creaOAccoda();
      const nuovo = this.nuovo();
      // Si scarta solo la bozza di questo modulo: da un lavoro pianificato quella salvata è di un altro intervento.
      if (nuovo && this.bozzaAttiva()) {
        this.bozzaAttiva.set(false);
        await this.bozzaSrv.scarta();
      }
      if (!salvato) {
        await this.avvisa('Salvato sul telefono, verrà inviato appena c\'è rete', 'medium');
        await this.indietro(this.data());
      } else {
        if (salvato.avvisi.includes(AVVISO_OLTRE_10_ORE)) await this.avvisa('Più di 10 ore oggi: controlla', 'warning');
        if (salvato.avvisi.includes(AVVISO_ASSENZA)) await this.avvisa('Hai un\'assenza registrata per questo giorno', 'warning');
        await this.indietro(salvato.data);
      }
      // Dopo il primo intervento salvato si propongono (una volta) i promemoria sul telefono.
      if (nuovo) void this.notifiche.proponiDopoIntervento();
    } catch (e) {
      await this.gestisciErrore(e);
    } finally {
      this.inCorso.set(false);
    }
  }

  /**
   * Nuovo intervento con una chiave generata qui: senza rete (o se la richiesta non arriva al server) finisce nella
   * coda con la stessa chiave, così se il server l'aveva salvato il reinvio non crea un doppione. Null = in coda.
   */
  private async creaOAccoda(): Promise<Intervento | null> {
    if (this.perConto()) return this.creaPerConto();
    const richiesta = { ...this.richiesta(), chiaveClient: crypto.randomUUID() };
    if (this.connessione.online()) {
      try {
        return await this.api.crea(richiesta);
      } catch (e) {
        const irraggiungibile = erroreDiRete(e) || (e instanceof HttpErrorResponse && [502, 503, 504].includes(e.status));
        if (!irraggiungibile) throw e;
      }
    }
    await this.coda.accoda(richiesta, richiesta.chiaveClient);
    this.api.ricordaMezzoUsato(richiesta.mezzoId);
    return null;
  }

  /** Per un'altra persona: solo online con le API amministrative (la persona è indicata, la modifica non la cambia). */
  private async creaPerConto(): Promise<Intervento> {
    if (!this.connessione.online()) throw new Error(SERVE_CONNESSIONE_PER_ALTRI);
    try {
      return daAdmin(await this.adminApi.crea({ ...this.richiesta(), dipendenteId: this.perConto()! }));
    } catch (e) {
      if (erroreDiRete(e) || (e instanceof HttpErrorResponse && [502, 503, 504].includes(e.status)))
        throw new Error(SERVE_CONNESSIONE_PER_ALTRI);
      throw e;
    }
  }

  /** Ferie o permesso registrati dalla seconda scheda: conferma e ritorno alla giornata. */
  async assenzaSalvata(e: EsitoAssenza) {
    await this.avvisa(messaggioAssenzeSalvate(e.dato), 'success');
    await this.indietro(this.giornoAssenza());
  }

  async elimina() {
    const id = this.id();
    const chiave = this.chiaveCoda();
    if (!id && !chiave) return;
    const conferma = await this.alert.create({
      header: chiave ? 'Scartare l\'intervento non inviato?' : 'Eliminare l\'intervento?',
      message: `${this.cliente()?.nome ?? ''} · ${durata(this.minutiTotali())}`,
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: chiave ? 'Scarta' : 'Elimina', role: 'destructive' }],
    });
    await conferma.present();
    if ((await conferma.onDidDismiss()).role !== 'destructive') return;
    try {
      if (chiave) {
        await this.coda.scarta(chiave);
        await this.avvisa('Intervento scartato', 'medium');
        await this.indietro(this.data());
        return;
      }
      await (this.admin() || this.perConto() ? this.adminApi.elimina(id!) : this.api.elimina(id!));
      await this.avvisa('Intervento eliminato', 'medium');
      await this.indietro(this.data());
    } catch (e) {
      await this.gestisciErrore(e);
    }
  }

  /** Dopo salvataggio o eliminazione: la giornata in Oggi, o l'elenco del mese per l'amministratore. */
  private indietro(data: string) {
    const [anno, mese] = data.split('-').map(Number);
    return this.admin()
      ? this.nav.navigateBack(['/mese', 'interventi'], { queryParams: { anno, mese, intervento: this.id() } })
      : this.nav.navigateBack(['/oggi'], { queryParams: { data, ...(this.perConto() ? { dipendente: this.perConto() } : {}) } });
  }

  /** 409 = mese chiuso: lo si dice chiaramente, il modulo non si può salvare. */
  private async gestisciErrore(e: unknown) {
    const msg = messaggio(e);
    if (e instanceof HttpErrorResponse && e.status === 409) {
      const a = await this.alert.create({ header: 'Non modificabile', message: msg, buttons: ['OK'] });
      await a.present();
    }
    this.errore.set(msg);
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color, position: 'top' });
    await t.present();
  }
}

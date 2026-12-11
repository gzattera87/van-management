import { Component, computed, inject, signal, DestroyRef } from '@angular/core';
import { addIcons } from 'ionicons';
import { add, chevronBack, chevronForward } from 'ionicons/icons';
import {
  IonBadge, IonButton, IonButtons, IonChip, IonContent, IonFab, IonFabButton, IonHeader, IonIcon, IonItem, IonLabel,
  IonList, IonListHeader, IonNote, IonSegment, IonSegmentButton, IonSelect, IonSelectOption, IonTitle, IonToolbar,
  ModalController, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { daIso, dataIt, etichettaGiorno, etichettaMese, oggiIso, oraBreve, spostaGiorni } from '../../core/formati';
import { AssegnazioneLavoro, GiornoOccupazione, LavoroPianificato, Occupazione, OccupazioneDipendente } from '../../core/modelli';
import {
  giorniMese, giorniSettimana, lunediDi, perDipendente, perGiorno, PersonaGriglia, PianificazioneService, primoDelMese, spostaMesi,
  weekend,
} from '../../core/pianificazione.service';
import { IndicatoreOccupazioneComponent } from './indicatore-occupazione.component';
import { ModaleLavoro } from './lavoro-pianificato.modal';

/** Sotto questa larghezza la griglia non ci sta: si passa all'elenco per giorno. */
const SCHERMO_LARGO = '(min-width: 900px)';

/** Preferenza del dispositivo (non dell'azienda): la vista con cui si riapre la schermata. */
export const CHIAVE_VISTA = 'pianificazione.vista';
export type VistaPianificazione = 'settimana' | 'mese';

const INTESTAZIONI_MESE = ['Lun', 'Mar', 'Mer', 'Gio', 'Ven', 'Sab', 'Dom'];

function vistaSalvata(): VistaPianificazione {
  try {
    return localStorage.getItem(CHIAVE_VISTA) === 'mese' ? 'mese' : 'settimana';
  } catch {
    return 'settimana';
  }
}

const STATI = {
  DaFare: { testo: 'Da fare', colore: 'primary' },
  Svolto: { testo: 'Svolto', colore: 'success' },
  NonSvolto: { testo: 'Non svolto', colore: 'danger' },
} as const;

/**
 * Pianificazione (Amministratore). Settimana: griglia dipendenti × giorni su schermo largo, elenco per giorno sul
 * telefono, con lo stato di ogni assegnato. Mese: un riquadro per giorno con il numero di lavori. In entrambe
 * l'occupazione delle giornate (ore pianificate su capienza); filtri per dipendente e cliente.
 */
@Component({
  selector: 'app-pianificazione',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonList, IonListHeader, IonItem, IonLabel,
    IonNote, IonChip, IonBadge, IonSelect, IonSelectOption, IonFab, IonFabButton, IonSegment, IonSegmentButton,
    IndicatoreOccupazioneComponent,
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
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          @if (vista() === 'mese') {
            <ion-button (click)="sposta(-1)" aria-label="Mese precedente" data-testid="mese-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
          } @else {
            <ion-button (click)="sposta(-1)" aria-label="Settimana precedente" data-testid="settimana-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
          }
        </ion-buttons>
        <ion-title class="ion-text-center" [attr.data-testid]="vista() === 'mese' ? 'mese' : 'settimana'">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          @if (vista() === 'mese') {
            <ion-button (click)="sposta(1)" aria-label="Mese successivo" data-testid="mese-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
            <ion-button (click)="vaiAOggi()" data-testid="questo-mese">Oggi</ion-button>
          } @else {
            <ion-button (click)="sposta(1)" aria-label="Settimana successiva" data-testid="settimana-successiva"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
            <ion-button (click)="vaiAOggi()" data-testid="questa-settimana">Oggi</ion-button>
          }
        </ion-buttons>
      </ion-toolbar>
      <ion-toolbar>
        <ion-segment [value]="vista()" (ionChange)="cambiaVista($event.detail.value)" data-testid="selettore-vista">
          <ion-segment-button value="settimana" data-testid="vista-settimana"><ion-label>Settimana</ion-label></ion-segment-button>
          <ion-segment-button value="mese" data-testid="vista-mese"><ion-label>Mese</ion-label></ion-segment-button>
        </ion-segment>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <div class="filtri">
        <ion-item>
          <ion-select label="Dipendente" interface="action-sheet" [value]="dipendenteId()" (ionChange)="filtraDipendente($event.detail.value)" data-testid="filtro-dipendente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (p of persone(); track p.dipendenteId) { <ion-select-option [value]="p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select label="Cliente" interface="action-sheet" [value]="clienteId()" (ionChange)="filtraCliente($event.detail.value)" data-testid="filtro-cliente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (c of clienti(); track c.id) { <ion-select-option [value]="c.id">{{ c.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
      </div>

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
      } @else if (largo()) {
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
                          (click)="apri(v.lavoro)" data-testid="voce-griglia">
                          <strong>{{ v.lavoro.oraInizio ? ora(v.lavoro.oraInizio) + ' · ' : '' }}{{ v.lavoro.clienteNome }}</strong><br />
                          {{ v.lavoro.indirizzoEtichetta ?? v.lavoro.indirizzo }}<br />
                          {{ descriviStato(v.lavoro, v.assegnazione) }}
                        </button>
                      }
                      <ion-button fill="clear" size="small" aria-label="Pianifica" (click)="nuovo(c.data, r.persona.dipendenteId)"><ion-icon slot="icon-only" name="add" /></ion-button>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <ion-list lines="full">
          @for (g of elenco(); track g.data) {
            <ion-list-header data-testid="giorno-pianificazione" [id]="'giorno-' + g.data">
              <ion-label>
                {{ etichetta(g.data) }}
                @if (occupazioneGiorno(g.data); as o) {
                  <app-occupazione [minuti]="o.minutiPianificati" [capienza]="o.minutiCapienza" [stima]="o.stima" />
                }
              </ion-label>
              <ion-button fill="clear" (click)="nuovo(g.data)" [attr.aria-label]="'Pianifica ' + etichetta(g.data)"><ion-icon slot="icon-only" name="add" /></ion-button>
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
              <ion-item button (click)="apri(l)" [class.annullato]="l.stato === 'Annullato'" data-testid="voce-lavoro">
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
              <ion-item lines="none"><ion-note>Nessun lavoro</ion-note></ion-item>
            }
          }
        </ion-list>
      }

      <ion-fab slot="fixed" vertical="bottom" horizontal="end">
        <ion-fab-button (click)="nuovo()" aria-label="Nuovo lavoro" data-testid="nuovo-lavoro"><ion-icon name="add" /></ion-fab-button>
      </ion-fab>
    </ion-content>`,
})
export class PianificazionePage implements ViewWillEnter {
  private readonly api = inject(PianificazioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);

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
    if (this.vista() === 'mese') {
      const d = daIso(this.meseCorrente());
      const t = etichettaMese(d.getFullYear(), d.getMonth() + 1);
      return t.charAt(0).toUpperCase() + t.slice(1);
    }
    return `${dataIt(this.lunedi()).slice(0, 5)} – ${dataIt(spostaGiorni(this.lunedi(), 6)).slice(0, 5)}`;
  });
  /** Giorni caricati: la settimana, oppure le settimane intere del mese. */
  readonly intervallo = computed(() => (this.vista() === 'mese' ? giorniMese(this.meseCorrente()) : this.giorni()));
  private readonly occupazionePerData = computed(
    () => new Map((this.occupazione()?.giorni ?? []).map((g) => [g.data, g] as const)),
  );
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
    addIcons({ add, chevronBack, chevronForward });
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
    void this.caricaAnagrafiche();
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

  /** Settimana o mese precedente (-1) o successivo (+1). */
  sposta(verso: number): Promise<void> {
    if (this.vista() === 'mese') this.meseCorrente.update((m) => spostaMesi(m, verso));
    else this.lunedi.update((l) => spostaGiorni(l, 7 * verso));
    return this.carica();
  }

  vaiAOggi(): Promise<void> {
    const oggi = oggiIso();
    this.lunedi.set(lunediDi(oggi));
    this.meseCorrente.set(primoDelMese(oggi));
    return this.carica();
  }

  /**
   * Dalla settimana al mese del suo lunedì; dal mese alla settimana di oggi se è il mese corrente, altrimenti a quella
   * che contiene il primo del mese.
   */
  cambiaVista(valore: unknown): Promise<void> {
    const nuova: VistaPianificazione = valore === 'mese' ? 'mese' : 'settimana';
    if (nuova === this.vista()) return Promise.resolve();
    if (nuova === 'mese') {
      this.meseCorrente.set(primoDelMese(this.lunedi()));
    } else {
      const oggi = oggiIso();
      this.lunedi.set(lunediDi(this.meseCorrente() === primoDelMese(oggi) ? oggi : this.meseCorrente()));
    }
    this.impostaVista(nuova);
    return this.carica();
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

  filtraDipendente(id: number | null) {
    this.dipendenteId.set(id);
    return this.carica();
  }

  filtraCliente(id: number | null) {
    this.clienteId.set(id);
    return this.carica();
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

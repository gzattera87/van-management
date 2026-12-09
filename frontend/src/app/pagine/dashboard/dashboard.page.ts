import { Component, computed, inject, signal } from '@angular/core';
import {
  IonCard, IonCardContent, IonCardHeader, IonCardTitle, IonContent, IonHeader, IonLabel, IonNote, IonSegment,
  IonSegmentButton, IonSpinner, IonText, IonTitle, IonToolbar, ViewWillEnter,
} from '@ionic/angular';
import {
  AndamentoMese, calcolaKpi, Dashboard, DashboardAttivita, DashboardAttrezzatura, DashboardCliente, DashboardDipendente,
  DashboardService, IntervalloMesi, intervalloPreimpostato, Preimpostato, testoCoperturaMargine,
} from '../../core/dashboard.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, euro, numeroIt } from '../../core/formati';
import { Colonna, TabellaOrdinabileComponent } from './tabella-ordinabile';

type Scelta = Preimpostato | 'personalizzato';

const formatoMeseBreve = new Intl.DateTimeFormat('it-IT', { month: 'short' });
const formatoMeseLungo = new Intl.DateTimeFormat('it-IT', { month: 'long', year: 'numeric' });
const dataMese = (m: string) => { const [a, n] = m.split('-').map(Number); return new Date(a, n - 1, 1); };

const ore = (minuti: number) => durata(minuti);
const euroONulla = (v: number | null) => (v === null ? '—' : euro(v));

/** Geometria del grafico: una colonna per mese, barra dell'anno prima (grigia) e del periodo (colore primario). */
const LARGHEZZA_MESE = 48;
const ALTEZZA = 180;
const MARGINE_BASSO = 22;

/**
 * Scheda "Dashboard" dell'Amministratore: per un intervallo di mesi (predefinito gli ultimi 12) mostra le card KPI
 * (imponibile, ore, €/ora medio, margine sulla manodopera, trasferte), l'andamento mensile con il confronto sull'anno
 * prima e le tabelle ordinabili di clienti, attività, dipendenti e attrezzature. I mesi non chiusi sono provvisori.
 */
@Component({
  selector: 'app-dashboard',
  imports: [
    IonHeader, IonToolbar, IonTitle, IonContent, IonSegment, IonSegmentButton, IonLabel, IonCard, IonCardHeader,
    IonCardTitle, IonCardContent, IonNote, IonText, IonSpinner, TabellaOrdinabileComponent,
  ],
  styles: `
    .intervallo { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 8px 12px 0; }
    .intervallo label { display: flex; align-items: center; gap: 4px; font-size: 0.85rem; }
    .intervallo input { font: inherit; padding: 2px 4px; border: 1px solid var(--ion-color-step-200, #ccc); border-radius: 6px;
      background: transparent; color: inherit; }
    .kpi { display: grid; grid-template-columns: repeat(2, 1fr); gap: 8px; padding: 8px 12px; }
    @media (min-width: 768px) { .kpi { grid-template-columns: repeat(5, 1fr); } }
    .kpi > div { border: 1px solid var(--ion-color-step-150, #ddd); border-radius: 10px; padding: 8px 10px; }
    .kpi span { font-size: 0.8rem; color: var(--ion-color-medium); display: block; }
    .kpi strong { font-size: 1.2rem; display: block; }
    .kpi small { font-size: 0.75rem; color: var(--ion-color-medium); display: block; }
    .griglia { display: grid; grid-template-columns: 1fr; }
    @media (min-width: 992px) { .griglia { grid-template-columns: 1fr 1fr; align-items: start; } }
    .grafico { overflow-x: auto; }
    .grafico svg { display: block; min-width: 100%; }
    .grafico text { font-size: 10px; fill: var(--ion-color-medium); }
    .barra-prima { fill: var(--ion-color-step-300, #b3b3b3); }
    .barra { fill: var(--ion-color-primary); }
    .barra.provvisoria { fill-opacity: 0.5; }
    .legenda { display: flex; flex-wrap: wrap; gap: 12px; font-size: 0.8rem; margin-top: 6px; }
    .legenda i { display: inline-block; width: 10px; height: 10px; border-radius: 2px; margin-right: 4px; vertical-align: -1px; }
    .caricamento { display: flex; justify-content: center; padding: 24px; }
  `,
  template: `
    <ion-header>
      <ion-toolbar><ion-title>Dashboard</ion-title></ion-toolbar>
      <ion-toolbar>
        <ion-segment [value]="scelta()" (ionChange)="preimposta($event.detail.value)" data-testid="intervallo">
          <ion-segment-button value="12mesi" data-testid="intervallo-12mesi"><ion-label>12 mesi</ion-label></ion-segment-button>
          <ion-segment-button value="anno" data-testid="intervallo-anno"><ion-label>Quest'anno</ion-label></ion-segment-button>
          <ion-segment-button value="annoScorso" data-testid="intervallo-anno-scorso"><ion-label>Anno scorso</ion-label></ion-segment-button>
          <ion-segment-button value="personalizzato" data-testid="intervallo-personalizzato"><ion-label>Altro</ion-label></ion-segment-button>
        </ion-segment>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      @if (scelta() === 'personalizzato') {
        <div class="intervallo">
          <label>Dal <input type="month" [value]="intervallo().dal" (change)="imposta('dal', $any($event.target).value)" data-testid="dal" /></label>
          <label>Al <input type="month" [value]="intervallo().al" (change)="imposta('al', $any($event.target).value)" data-testid="al" /></label>
        </div>
      }
      <ion-note class="ion-padding-horizontal" data-testid="periodo">{{ testoPeriodo() }}</ion-note>
      @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }

      @if (dati(); as d) {
        @if (kpi(); as k) {
          <div class="kpi" data-testid="kpi">
            <div><span>Imponibile</span><strong data-testid="kpi-imponibile">{{ euro(k.imponibile) }}</strong>
              @if (k.provvisorio) { <small>con mesi provvisori</small> }</div>
            <div><span>Ore lavorate</span><strong data-testid="kpi-ore">{{ ore(k.minuti) }}</strong></div>
            <div><span>€/ora medio</span><strong data-testid="kpi-euro-ora">{{ euroONulla(k.euroOra) }}</strong></div>
            <div><span>Margine manodopera</span><strong data-testid="kpi-margine">{{ euroONulla(k.margine) }}</strong>
              @if (coperturaMargine(); as t) { <small data-testid="copertura-margine">{{ t }}</small> }</div>
            <div><span>Trasferte</span><strong data-testid="kpi-trasferte">{{ euro(d.trasferte.importo) }}</strong>
              <small>{{ numeroIt(d.trasferte.km) }} km · {{ numeroIt(d.trasferte.incidenzaPercentuale) }}% del totale</small></div>
          </div>
        }

        <ion-card>
          <ion-card-header><ion-card-title>Andamento mensile</ion-card-title></ion-card-header>
          <ion-card-content>
            <div class="grafico" data-testid="grafico-andamento">
              <svg [attr.width]="grafico().larghezza" [attr.height]="altezzaSvg" [attr.viewBox]="'0 0 ' + grafico().larghezza + ' ' + altezzaSvg"
                role="img" aria-label="Imponibile per mese con l'anno precedente">
                @for (b of grafico().colonne; track b.mese) {
                  <g [attr.data-testid]="'mese-' + b.mese" [attr.data-provvisorio]="b.provvisorio">
                    <rect class="barra-prima" [attr.x]="b.x + 6" [attr.y]="b.yPrima" width="16" [attr.height]="b.hPrima">
                      <title>{{ b.etichettaLunga }} anno prima: {{ euro(b.prima) }}</title>
                    </rect>
                    <rect class="barra" [class.provvisoria]="b.provvisorio" [attr.x]="b.x + 24" [attr.y]="b.y" width="16" [attr.height]="b.h">
                      <title>{{ b.etichettaLunga }}: {{ euro(b.valore) }} · {{ ore(b.minuti) }}{{ b.provvisorio ? ' (provvisorio)' : '' }}</title>
                    </rect>
                    <text [attr.x]="b.x + 24" [attr.y]="altezzaSvg - 6" text-anchor="middle">{{ b.etichetta }}{{ b.provvisorio ? '*' : '' }}</text>
                  </g>
                }
              </svg>
            </div>
            <div class="legenda">
              <span><i class="barra" style="background: var(--ion-color-primary)"></i>Periodo</span>
              <span><i style="background: var(--ion-color-step-300, #b3b3b3)"></i>Stesso mese, anno prima</span>
              <span>* provvisorio (mese non chiuso)</span>
            </div>
          </ion-card-content>
        </ion-card>

        <div class="griglia">
          <ion-card>
            <ion-card-header><ion-card-title>Clienti</ion-card-title></ion-card-header>
            <ion-card-content><app-tabella-ordinabile testid="tabella-clienti" [righe]="d.clienti" [colonne]="colClienti" /></ion-card-content>
          </ion-card>
          <ion-card>
            <ion-card-header><ion-card-title>Dipendenti</ion-card-title></ion-card-header>
            <ion-card-content><app-tabella-ordinabile testid="tabella-dipendenti" [righe]="d.dipendenti" [colonne]="colDipendenti" /></ion-card-content>
          </ion-card>
          <ion-card>
            <ion-card-header><ion-card-title>Attività</ion-card-title></ion-card-header>
            <ion-card-content><app-tabella-ordinabile testid="tabella-attivita" [righe]="d.attivita" [colonne]="colAttivita" /></ion-card-content>
          </ion-card>
          <ion-card>
            <ion-card-header><ion-card-title>Attrezzature e materiali</ion-card-title></ion-card-header>
            <ion-card-content><app-tabella-ordinabile testid="tabella-attrezzature" [righe]="d.attrezzature" [colonne]="colAttrezzature" /></ion-card-content>
          </ion-card>
        </div>
      } @else if (!errore()) {
        <div class="caricamento"><ion-spinner /></div>
      }
    </ion-content>
  `,
})
export class DashboardPage implements ViewWillEnter {
  private readonly servizio = inject(DashboardService);

  readonly euro = euro;
  readonly euroONulla = euroONulla;
  readonly numeroIt = numeroIt;
  readonly ore = ore;
  readonly altezzaSvg = ALTEZZA + MARGINE_BASSO;

  readonly scelta = signal<Scelta>('12mesi');
  readonly intervallo = signal<IntervalloMesi>(intervalloPreimpostato('12mesi'));
  readonly dati = signal<Dashboard | null>(null);
  readonly errore = signal<string | null>(null);
  private richiesta = 0;

  readonly kpi = computed(() => {
    const d = this.dati();
    return d ? calcolaKpi(d.andamento, d.dipendenti) : null;
  });
  readonly coperturaMargine = computed(() => {
    const k = this.kpi();
    return k ? testoCoperturaMargine(k) : null;
  });

  readonly testoPeriodo = computed(() => {
    const { dal, al } = this.intervallo();
    return dal === al ? formatoMeseLungo.format(dataMese(dal))
      : `Da ${formatoMeseLungo.format(dataMese(dal))} a ${formatoMeseLungo.format(dataMese(al))}`;
  });

  readonly grafico = computed(() => {
    const andamento: AndamentoMese[] = this.dati()?.andamento ?? [];
    const massimo = Math.max(1, ...andamento.flatMap((m) => [m.imponibile, m.imponibileAnnoPrima]));
    const altezza = (v: number) => Math.max(v > 0 ? 1 : 0, Math.round(v / massimo * (ALTEZZA - 8)));
    const colonne = andamento.map((m, n) => {
      const h = altezza(m.imponibile);
      const hPrima = altezza(m.imponibileAnnoPrima);
      return {
        mese: m.mese, x: n * LARGHEZZA_MESE, valore: m.imponibile, prima: m.imponibileAnnoPrima, minuti: m.minuti,
        provvisorio: m.provvisorio, h, y: ALTEZZA - h, hPrima, yPrima: ALTEZZA - hPrima,
        etichetta: formatoMeseBreve.format(dataMese(m.mese)), etichettaLunga: formatoMeseLungo.format(dataMese(m.mese)),
      };
    });
    return { colonne, larghezza: Math.max(LARGHEZZA_MESE, colonne.length * LARGHEZZA_MESE) };
  });

  readonly colClienti: Colonna<DashboardCliente>[] = [
    { chiave: 'nome', etichetta: 'Cliente' },
    { chiave: 'imponibile', etichetta: 'Imponibile', numerica: true, formato: (v) => euro(v as number) },
    { chiave: 'minuti', etichetta: 'Ore', numerica: true, formato: (v) => ore(v as number) },
    { chiave: 'euroOra', etichetta: '€/ora', numerica: true, formato: (v) => euroONulla(v as number | null) },
  ];
  readonly colDipendenti: Colonna<DashboardDipendente>[] = [
    { chiave: 'nome', etichetta: 'Dipendente' },
    { chiave: 'minuti', etichetta: 'Ore', numerica: true, formato: (v) => ore(v as number) },
    { chiave: 'importoManodopera', etichetta: 'Manodopera', numerica: true, formato: (v) => euro(v as number) },
    { chiave: 'costoInterno', etichetta: 'Costo interno', numerica: true, formato: (v) => euroONulla(v as number | null) },
    { chiave: 'margine', etichetta: 'Margine', numerica: true, formato: (v) => euroONulla(v as number | null) },
  ];
  readonly colAttivita: Colonna<DashboardAttivita>[] = [
    { chiave: 'nome', etichetta: 'Attività' },
    { chiave: 'minuti', etichetta: 'Ore', numerica: true, formato: (v) => ore(v as number) },
    { chiave: 'importo', etichetta: 'Importo', numerica: true, formato: (v) => euro(v as number) },
  ];
  readonly colAttrezzature: Colonna<DashboardAttrezzatura>[] = [
    { chiave: 'nome', etichetta: 'Attrezzatura' },
    {
      chiave: 'quantita', etichetta: 'Utilizzo', numerica: true,
      formato: (v, r) => (r.tipoCosto === 'Orario' ? `${numeroIt(v as number)} h` : `${numeroIt(v as number)} unità`),
    },
    { chiave: 'importo', etichetta: 'Importo', numerica: true, formato: (v) => euro(v as number) },
  ];

  ionViewWillEnter() { void this.carica(); }

  preimposta(valore: unknown) {
    const s = valore as Scelta;
    this.scelta.set(s);
    if (s === 'personalizzato') return;
    this.intervallo.set(intervalloPreimpostato(s));
    void this.carica();
  }

  imposta(estremo: keyof IntervalloMesi, valore: string) {
    if (!/^\d{4}-\d{2}$/.test(valore)) return;
    const i = { ...this.intervallo(), [estremo]: valore };
    // Estremi invertiti: si allinea l'altro.
    if (i.dal > i.al) { if (estremo === 'dal') i.al = i.dal; else i.dal = i.al; }
    this.intervallo.set(i);
    void this.carica();
  }

  async carica() {
    // Solo l'ultima richiesta aggiorna la pagina (cambi rapidi di intervallo).
    const n = ++this.richiesta;
    this.errore.set(null);
    try {
      const d = await this.servizio.leggi(this.intervallo());
      if (n === this.richiesta) this.dati.set(d);
    } catch (e) {
      if (n === this.richiesta) { this.dati.set(null); this.errore.set(messaggioErroreApi(e)); }
    }
  }
}

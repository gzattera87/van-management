import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { addIcons } from 'ionicons';
import {
  alertCircleOutline, checkmarkCircle, chevronBack, chevronForward, documentTextOutline, downloadOutline, hourglassOutline,
  listOutline, lockClosed, refreshOutline,
} from 'ionicons/icons';
import {
  AlertController, IonBadge, IonButton, IonButtons, IonCard, IonCardContent, IonCardHeader, IonCardTitle, IonContent,
  IonHeader, IonIcon, IonItem, IonLabel, IonList, IonListHeader, IonModal, IonNote, IonSegment, IonSegmentButton, IonText,
  IonTitle, IonToolbar, ModalController, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { eccessoConsuntivo, testoConsuntivoOltreCanone } from '../../core/canoni';
import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { durata, etichettaGiorno, etichettaMese, euro, meseDiLavoro } from '../../core/formati';
import { Anomalia, MeseAnno, Periodo, Ricalcolo, RiepilogoCliente, RiepilogoClienti, StatoPeriodo, TipoAnomalia } from '../../core/modelli';
import { PeriodiService } from '../../core/periodi.service';
import { ModaleCliente } from '../anagrafiche/modali-clienti';
import { avvisoTotaleCambiato, badgeFatturazione, ETICHETTE_ANOMALIE, ETICHETTE_STATO } from './fatturazione';
import { ProspettoOreComponent } from './prospetto-ore';

/** Tab della scheda: chiusura e fatturazione, oppure prospetto ore per le paghe. */
type Vista = 'chiusura' | 'ore';

const ANOMALIE_DA_CONFERMARE = 'Ci sono anomalie da confermare';
const STATI: StatoPeriodo[] = ['Aperto', 'InVerifica', 'Chiuso'];
const formatoMeseBreve = new Intl.DateTimeFormat('it-IT', { month: 'short' });

/**
 * Scheda "Mese" dell'Amministratore: guida la chiusura (verifica → ricalcolo → chiusura), mostra le anomalie e i clienti
 * del mese con lo stato di fatturazione; da qui si aprono report, PDF ed Excel. Due colonne sugli schermi larghi.
 * Il tab "Ore" mostra il prospetto ore del mese per le paghe.
 */
@Component({
  selector: 'app-mese',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonCard, IonCardHeader, IonCardTitle,
    IonCardContent, IonList, IonListHeader, IonItem, IonLabel, IonNote, IonBadge, IonText, IonModal, IonSegment,
    IonSegmentButton, ProspettoOreComponent,
  ],
  styles: `
    .anno { display: flex; gap: 6px; overflow-x: auto; padding: 8px 12px 0; }
    .anno button {
      flex: 0 0 auto; border: 1px solid var(--ion-color-step-200, #ccc); background: none; color: inherit;
      border-radius: 16px; padding: 4px 10px; font-size: 0.8rem; display: flex; align-items: center; gap: 4px;
    }
    .anno button.scelto { background: var(--ion-color-primary); color: var(--ion-color-primary-contrast); border-color: transparent; }
    .colonne { display: grid; grid-template-columns: 1fr; }
    @media (min-width: 992px) { .colonne { grid-template-columns: 1fr 1fr; align-items: start; } }
    .stepper { display: flex; align-items: center; gap: 6px; margin-bottom: 12px; }
    .passo { padding: 4px 10px; border-radius: 12px; background: var(--ion-color-step-100, #eee); font-size: 0.85rem; }
    .passo.attivo { background: var(--ion-color-primary); color: var(--ion-color-primary-contrast); font-weight: 600; }
    .kpi { display: grid; grid-template-columns: repeat(2, 1fr); gap: 4px 16px; margin-bottom: 8px; }
    .kpi strong { font-size: 1.1rem; display: block; }
    .azioni { display: flex; flex-wrap: wrap; gap: 4px; }
    .registro { font-size: 0.8rem; margin-top: 8px; }
    .registro p { margin: 2px 0; }
    .gruppo { font-weight: 600; margin: 8px 0 2px; }
    .link-anomalia { display: flex; flex-wrap: wrap; gap: 2px; }
    .totale { font-weight: 600; }
    .badge-canone { margin-left: 8px; vertical-align: middle; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="sposta(-1)" aria-label="Mese precedente" data-testid="mese-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="mese">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(1)" aria-label="Mese successivo" data-testid="mese-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
        </ion-buttons>
      </ion-toolbar>
      <ion-toolbar>
        <ion-segment [value]="vista()" (ionChange)="cambiaVista($event.detail.value)" data-testid="vista">
          <ion-segment-button value="chiusura" data-testid="vista-chiusura"><ion-label>Chiusura</ion-label></ion-segment-button>
          <ion-segment-button value="ore" data-testid="vista-ore"><ion-label>Ore</ion-label></ion-segment-button>
        </ion-segment>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <div class="anno" data-testid="anno">
        @for (m of mesiAnno(); track m.mese) {
          <button [class.scelto]="m.mese === mese()" (click)="vai(anno(), m.mese)" [attr.data-testid]="'mese-anno-' + m.mese">
            {{ meseBreve(m.mese) }}
            @if (m.stato === 'Chiuso') { <ion-icon name="lock-closed" aria-label="Chiuso" /> }
            @if (m.stato === 'InVerifica') { <ion-icon name="hourglass-outline" aria-label="In verifica" /> }
            @if (m.clientiDaFatturare) { <ion-badge color="warning" [attr.data-testid]="'da-fatturare-' + m.mese">{{ m.clientiDaFatturare }}</ion-badge> }
          </button>
        }
      </div>

      @if (vista() === 'ore') {
        <app-prospetto-ore [anno]="anno()" [mese]="mese()" />
      } @else {
      <div class="colonne">
        <div>
          @if (periodo(); as p) {
            <ion-card data-testid="card-stato">
              <ion-card-content>
                <div class="stepper">
                  @for (s of stati; track s; let ultimo = $last) {
                    <span class="passo" [class.attivo]="s === p.stato" [attr.data-testid]="s === p.stato ? 'stato' : null">{{ etichettaStato[s] }}</span>
                    @if (!ultimo) { <span>›</span> }
                  }
                </div>
                <div class="kpi" data-testid="kpi">
                  <span>Interventi <strong>{{ p.kpi.interventi }}</strong></span>
                  <span>Ore <strong>{{ durata(p.kpi.minuti) }}</strong></span>
                  <span>Clienti <strong>{{ p.kpi.clienti }}</strong></span>
                  <span>Imponibile <strong data-testid="kpi-imponibile">{{ euro(p.kpi.imponibile) }}</strong></span>
                </div>
                <div class="azioni">
                  @switch (p.stato) {
                    @case ('Aperto') {
                      <ion-button (click)="avviaVerifica()" [disabled]="inCorso()" data-testid="avvia-verifica">Avvia verifica</ion-button>
                      <ion-button fill="outline" (click)="anteprimaRicalcolo()" [disabled]="inCorso()" data-testid="ricalcola"><ion-icon slot="start" name="refresh-outline" />Ricalcola</ion-button>
                    }
                    @case ('InVerifica') {
                      <ion-button (click)="chiudi()" [disabled]="inCorso()" data-testid="chiudi">Chiudi il mese</ion-button>
                      <ion-button fill="outline" (click)="anteprimaRicalcolo()" [disabled]="inCorso()" data-testid="ricalcola"><ion-icon slot="start" name="refresh-outline" />Ricalcola</ion-button>
                      <ion-button fill="clear" (click)="riapriModifiche()" [disabled]="inCorso()" data-testid="riapri-modifiche">Riapri alle modifiche</ion-button>
                    }
                    @case ('Chiuso') {
                      <ion-button fill="outline" color="medium" (click)="riapri()" [disabled]="inCorso()" data-testid="riapri">Riapri il mese</ion-button>
                    }
                  }
                  <ion-button fill="clear" (click)="interventi()" data-testid="vai-interventi"><ion-icon slot="start" name="list-outline" />Interventi</ion-button>
                </div>
                @if (p.stato === 'Aperto') {
                  <ion-note>Con "Avvia verifica" gli operatori non possono più modificare gli interventi del mese.</ion-note>
                }
                @if (p.registro.length) {
                  <div class="registro" data-testid="registro">
                    @for (r of p.registro; track $index) {
                      <p>{{ dataOra(r.il) }} · {{ r.dipendente }}: {{ etichettaStato[r.daStato] }} → {{ etichettaStato[r.aStato] }}{{ r.motivo ? ' (' + r.motivo + ')' : '' }}</p>
                    }
                  </div>
                }
              </ion-card-content>
            </ion-card>

            @if (p.stato !== 'Chiuso') {
              <ion-card data-testid="card-anomalie">
                <ion-card-header>
                  <ion-card-title>Anomalie @if (p.anomalie.length) { <ion-badge color="warning">{{ p.anomalie.length }}</ion-badge> }</ion-card-title>
                </ion-card-header>
                <ion-card-content>
                  @for (g of gruppi(); track g.tipo) {
                    <div class="gruppo" [attr.data-testid]="'gruppo-' + g.tipo">{{ etichettaAnomalia[g.tipo] }} ({{ g.anomalie.length }})</div>
                    <ion-list lines="inset">
                      @for (a of g.anomalie; track a.chiave) {
                        <ion-item data-testid="anomalia">
                          <ion-label class="ion-text-wrap">
                            <ion-text [color]="a.bloccante ? 'danger' : ''"><p>{{ a.descrizione }}</p></ion-text>
                            <div class="link-anomalia">
                              @if (a.tipo === 'ClienteDaVerificare' || a.tipo === 'DistanzaMancante') {
                                <ion-button size="small" fill="clear" (click)="apriCliente(a.clienteId!)" data-testid="apri-cliente">Apri cliente</ion-button>
                              }
                              @if (a.tipo === 'TrasfertaDoppia' || a.tipo === 'PrezziNonAggiornati' || a.tipo === 'PropostaInAttesa') {
                                @for (id of a.interventiIds; track id; let n = $index) {
                                  <ion-button size="small" fill="clear" (click)="apriIntervento(id)" data-testid="apri-intervento">
                                    {{ a.interventiIds.length > 1 ? 'Intervento ' + (n + 1) : 'Apri intervento' }}
                                  </ion-button>
                                }
                              }
                              @if (a.tipo === 'GiornoSenzaOre' || a.tipo === 'GiornataLunga') {
                                <ion-button size="small" fill="clear" (click)="interventi(a.dipendenteId)" data-testid="apri-dipendente">Interventi del dipendente</ion-button>
                              }
                            </div>
                          </ion-label>
                          @if (!a.bloccante) {
                            <ion-button slot="end" size="small" fill="outline" color="medium" (click)="ignora(a)" data-testid="ignora">Ignora</ion-button>
                          }
                        </ion-item>
                      }
                    </ion-list>
                  } @empty {
                    <p data-testid="nessuna-anomalia"><ion-icon name="checkmark-circle" color="success" /> Nessuna anomalia</p>
                  }
                  @if (p.anomalieIgnorate) { <ion-note>{{ p.anomalieIgnorate }} ignorate</ion-note> }
                </ion-card-content>
              </ion-card>
            }
          }
        </div>

        <div>
          <ion-card data-testid="card-clienti">
            <ion-card-header>
              <ion-card-title>Clienti del mese</ion-card-title>
            </ion-card-header>
            <ion-list>
              @for (c of clienti()?.clienti ?? []; track c.clienteId) {
                <ion-item button (click)="apriReport(c)" data-testid="riga-cliente">
                  <ion-label>
                    <h3>{{ c.nome }}@if (aCanone(c)) { <ion-badge color="tertiary" class="badge-canone" data-testid="badge-canone">Canone</ion-badge> }</h3>
                    <p>
                      @if (aCanone(c)) { canone {{ euro(c.canone ?? 0) }} + extra {{ euro(c.extra ?? 0) }} · }
                      {{ durata(c.minuti) }} · imponibile {{ euro(c.imponibile) }}
                    </p>
                    @if (eccesso(c); as e) {
                      <ion-text color="warning"><p data-testid="consuntivo-oltre-canone"><ion-icon name="alert-circle-outline" /> {{ testoConsuntivo(e) }}</p></ion-text>
                    }
                    @if (c.fatturazione.totaleCambiato) {
                      <ion-text color="danger"><p data-testid="totale-cambiato"><ion-icon name="alert-circle-outline" /> {{ avvisoTotaleCambiato(c.fatturazione, c.totale) }}</p></ion-text>
                    }
                  </ion-label>
                  @if (badge(c); as b) { <ion-badge slot="end" [color]="b.colore" data-testid="badge-fatturazione">{{ b.testo }}</ion-badge> }
                </ion-item>
              } @empty {
                @if (clienti()) { <ion-item lines="none"><ion-label color="medium">Nessun intervento nel mese</ion-label></ion-item> }
              }
              @if (clienti()?.clienti?.length) {
                <ion-item lines="none" class="totale">
                  <ion-label>Totale {{ durata(clienti()!.minuti) }}</ion-label>
                  <ion-note slot="end" data-testid="totale-imponibile">{{ euro(clienti()!.imponibile) }} + IVA</ion-note>
                </ion-item>
              }
            </ion-list>
            <ion-card-content>
              <ion-button fill="outline" (click)="esportaExcel()" [disabled]="!clienti()?.clienti?.length" data-testid="esporta-excel">
                <ion-icon slot="start" name="download-outline" />Esporta Excel
              </ion-button>
            </ion-card-content>
          </ion-card>
        </div>
      </div>
      }

      <ion-modal [isOpen]="ricalcolo() !== null" (didDismiss)="ricalcolo.set(null)" data-testid="modale-ricalcolo">
        <ng-template>
          <ion-header>
            <ion-toolbar>
              <ion-title>Ricalcolo di {{ titolo() }}</ion-title>
              <ion-buttons slot="end"><ion-button (click)="ricalcolo.set(null)">Annulla</ion-button></ion-buttons>
            </ion-toolbar>
          </ion-header>
          <ion-content class="ion-padding">
            @if (ricalcolo(); as r) {
              <p>Con prezzi, distanze e impostazioni attuali il totale del mese passa da
                <strong data-testid="totale-attuale">{{ euro(r.totaleAttuale) }}</strong> a
                <strong data-testid="totale-nuovo">{{ euro(r.totaleNuovo) }}</strong>.</p>
              <ion-list>
                <ion-list-header><ion-label>Interventi che cambiano ({{ r.variazioni.length }})</ion-label></ion-list-header>
                @for (v of r.variazioni; track v.interventoId) {
                  <ion-item data-testid="variazione">
                    <ion-label><h3>{{ v.cliente }}</h3><p>{{ etichettaGiorno(v.data) }} · {{ v.dipendente }}</p></ion-label>
                    <ion-note slot="end">{{ euro(v.prima) }} → {{ euro(v.dopo) }}</ion-note>
                  </ion-item>
                } @empty {
                  <ion-item lines="none"><ion-label color="medium">Nessun intervento cambia: gli importi sono già aggiornati.</ion-label></ion-item>
                }
              </ion-list>
              <ion-button expand="block" (click)="applicaRicalcolo()" [disabled]="inCorso() || !r.variazioni.length" data-testid="applica-ricalcolo">Applica il ricalcolo</ion-button>
            }
          </ion-content>
        </ng-template>
      </ion-modal>
    </ion-content>`,
})
export class MesePage implements ViewWillEnter {
  private readonly api = inject(PeriodiService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly alert = inject(AlertController);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly durata = durata;
  readonly euro = euro;
  readonly etichettaGiorno = etichettaGiorno;
  readonly etichettaStato = ETICHETTE_STATO;
  readonly etichettaAnomalia = ETICHETTE_ANOMALIE;
  readonly avvisoTotaleCambiato = avvisoTotaleCambiato;
  readonly eccesso = eccessoConsuntivo;
  readonly testoConsuntivo = testoConsuntivoOltreCanone;
  readonly stati = STATI;

  readonly anno = signal(meseDiLavoro().anno);
  readonly mese = signal(meseDiLavoro().mese);
  readonly periodo = signal<Periodo | null>(null);
  readonly clienti = signal<RiepilogoClienti | null>(null);
  readonly mesiAnno = signal<MeseAnno[]>([]);
  readonly ricalcolo = signal<Ricalcolo | null>(null);
  readonly inCorso = signal(false);
  readonly vista = signal<Vista>('chiusura');

  readonly titolo = computed(() => etichettaMese(this.anno(), this.mese()));
  /** Anomalie raggruppate per tipo, nell'ordine dato dal server (bloccanti per prime). */
  readonly gruppi = computed(() => {
    const mappa = new Map<TipoAnomalia, Anomalia[]>();
    for (const a of this.periodo()?.anomalie ?? []) mappa.set(a.tipo, [...(mappa.get(a.tipo) ?? []), a]);
    return [...mappa].map(([tipo, anomalie]) => ({ tipo, anomalie }))
      .sort((x, y) => Number(y.anomalie[0].bloccante) - Number(x.anomalie[0].bloccante));
  });

  constructor() {
    addIcons({
      chevronBack, chevronForward, lockClosed, hourglassOutline, refreshOutline, listOutline, downloadOutline,
      checkmarkCircle, alertCircleOutline, documentTextOutline,
    });
  }

  ionViewWillEnter() {
    const q = this.route.snapshot.queryParamMap;
    const anno = Number(q.get('anno'));
    const mese = Number(q.get('mese'));
    if (anno && mese >= 1 && mese <= 12) { this.anno.set(anno); this.mese.set(mese); }
    this.vista.set(q.get('vista') === 'ore' ? 'ore' : 'chiusura');
    void this.carica();
  }

  /** Il tab scelto resta nell'URL, come anno e mese. */
  async cambiaVista(v: unknown) {
    this.vista.set(v === 'ore' ? 'ore' : 'chiusura');
    await this.router.navigate([], { queryParams: this.parametri(), replaceUrl: true });
  }

  private parametri() {
    return { anno: this.anno(), mese: this.mese(), ...(this.vista() === 'ore' ? { vista: 'ore' } : {}) };
  }

  meseBreve(m: number) { return formatoMeseBreve.format(new Date(this.anno(), m - 1, 1)); }
  dataOra(s: string) { return new Date(s).toLocaleString('it-IT', { dateStyle: 'short', timeStyle: 'short' }); }
  badge(c: RiepilogoCliente) { return badgeFatturazione(c.fatturazione, this.clienti()?.stato ?? 'Aperto'); }
  aCanone(c: RiepilogoCliente) { return typeof c.canone === 'number'; }

  async sposta(mesi: number) {
    const d = new Date(this.anno(), this.mese() - 1 + mesi, 1);
    await this.vai(d.getFullYear(), d.getMonth() + 1);
  }

  async vai(anno: number, mese: number) {
    this.anno.set(anno);
    this.mese.set(mese);
    await this.router.navigate([], { queryParams: this.parametri(), replaceUrl: true });
    await this.carica();
  }

  async carica() {
    const [anno, mese] = [this.anno(), this.mese()];
    try {
      const [p, c, a] = await Promise.all([this.api.leggi(anno, mese), this.api.clienti(anno, mese), this.api.anno(anno)]);
      if (anno !== this.anno() || mese !== this.mese()) return;
      this.periodo.set(p);
      this.clienti.set(c);
      this.mesiAnno.set(a);
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    }
  }

  // --- Transizioni ---

  avviaVerifica() {
    return this.esegui(() => this.api.avviaVerifica(this.anno(), this.mese()), 'Mese in verifica: gli operatori non possono più modificarlo');
  }

  riapriModifiche() {
    return this.esegui(() => this.api.riapriModifiche(this.anno(), this.mese()), 'Mese riaperto alle modifiche degli operatori');
  }

  /** Prima senza conferma: con anomalie aperte il server risponde 409 con l'elenco, e si chiede di confermare. */
  async chiudi() {
    this.inCorso.set(true);
    try {
      await this.api.chiudi(this.anno(), this.mese(), false);
      await this.chiuso();
    } catch (e) {
      const anomalie = e instanceof HttpErrorResponse && e.status === 409 && e.error?.title === ANOMALIE_DA_CONFERMARE
        ? (e.error.anomalie as Anomalia[] | undefined) ?? [] : null;
      if (anomalie === null) await this.mostra('Impossibile chiudere', messaggioErroreApi(e));
      else if (await this.conferma('Chiudere comunque?',
        `${anomalie.length === 1 ? "C'è 1 anomalia non risolta" : `Ci sono ${anomalie.length} anomalie non risolte`}. Dopo la chiusura nessuno potrà modificare il mese.`,
        'Chiudi il mese')) {
        try {
          await this.api.chiudi(this.anno(), this.mese(), true);
          await this.chiuso();
        } catch (e2) {
          await this.mostra('Impossibile chiudere', messaggioErroreApi(e2));
        }
      }
    } finally {
      this.inCorso.set(false);
      await this.carica();
    }
  }

  private chiuso() { return this.avvisa('Mese chiuso: i totali per cliente sono stati salvati', 'success'); }

  async riapri() {
    const fatturati = this.periodo()?.clientiFatturati ?? 0;
    const a = await this.alert.create({
      header: 'Riaprire il mese?',
      message: (fatturati ? 'Ci sono già fatture emesse per questo mese. ' : '') + 'Indica il motivo della riapertura.',
      inputs: [{ name: 'motivo', type: 'textarea', placeholder: 'Motivo', attributes: { maxlength: 500, 'data-testid': 'motivo' } }],
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Riapri', role: 'confirm' }],
    });
    await a.present();
    const { role, data } = await a.onDidDismiss<{ values: { motivo: string } }>();
    if (role !== 'confirm') return;
    const motivo = data?.values.motivo?.trim() ?? '';
    if (!motivo) return this.avvisa('Indica il motivo della riapertura', 'warning');
    return this.esegui(() => this.api.riapri(this.anno(), this.mese(), motivo), 'Mese riaperto: torna in verifica');
  }

  // --- Anomalie ---

  async ignora(a: Anomalia) {
    await this.esegui(() => this.api.ignora(this.anno(), this.mese(), a.chiave), 'Anomalia ignorata');
  }

  apriIntervento(id: number) { return this.router.navigate(['/mese', 'intervento', id]); }

  interventi(dipendenteId?: number | null) {
    const queryParams: Record<string, number> = { anno: this.anno(), mese: this.mese() };
    if (dipendenteId) queryParams['dipendenteId'] = dipendenteId;
    return this.router.navigate(['/mese', 'interventi'], { queryParams });
  }

  async apriCliente(id: number) {
    try {
      const dato = (await this.anagrafiche.clienti({})).find((c) => c.id === id);
      if (!dato) return this.avvisa('Cliente non trovato', 'warning');
      const m = await this.modal.create({ component: ModaleCliente, componentProps: { dato } });
      await m.present();
      await m.onWillDismiss();
      await this.carica();
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    }
  }

  // --- Ricalcolo ---

  async anteprimaRicalcolo() {
    this.inCorso.set(true);
    try {
      this.ricalcolo.set(await this.api.ricalcola(this.anno(), this.mese(), true));
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.inCorso.set(false);
    }
  }

  async applicaRicalcolo() {
    this.inCorso.set(true);
    try {
      const r = await this.api.ricalcola(this.anno(), this.mese(), false);
      this.ricalcolo.set(null);
      await this.avvisa(`Ricalcolo applicato: ${r.variazioni.length} interventi aggiornati`, 'success');
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.inCorso.set(false);
      await this.carica();
    }
  }

  // --- Clienti ed export ---

  apriReport(c: RiepilogoCliente) {
    return this.router.navigate(['/mese', 'cliente', c.clienteId], { queryParams: { anno: this.anno(), mese: this.mese() } });
  }

  async esportaExcel() {
    try {
      scaricaFile(await this.api.excel(this.anno(), this.mese()));
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    }
  }

  // --- Utilità ---

  private async esegui(azione: () => Promise<unknown>, ok: string) {
    this.inCorso.set(true);
    try {
      await azione();
      await this.avvisa(ok, 'success');
    } catch (e) {
      await this.mostra('Operazione non riuscita', messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
      await this.carica();
    }
  }

  private async conferma(header: string, message: string, testo: string): Promise<boolean> {
    const a = await this.alert.create({ header, message, buttons: [{ text: 'Annulla', role: 'cancel' }, { text: testo, role: 'confirm' }] });
    await a.present();
    return (await a.onDidDismiss()).role === 'confirm';
  }

  private async mostra(header: string, message: string) {
    const a = await this.alert.create({ header, message, buttons: ['OK'] });
    await a.present();
    await a.onDidDismiss();
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color });
    await t.present();
  }
}

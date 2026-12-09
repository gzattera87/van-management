import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { addIcons } from 'ionicons';
import { alertCircleOutline, downloadOutline, shareSocialOutline } from 'ionicons/icons';
import {
  IonBackButton, IonBadge, IonButton, IonButtons, IonCard, IonCardContent, IonCardHeader, IonCardSubtitle, IonCardTitle,
  IonContent, IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList, IonNote, IonSegment, IonSegmentButton, IonSelect,
  IonSelectOption, IonText, IonTitle, IonToggle, IonToolbar, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { messaggioErroreApi } from '../../core/errori';
import { condividiFile, scaricaFile } from '../../core/file';
import { descrizioneCanone, eccessoConsuntivo, testoConsuntivoOltreCanone } from '../../core/canoni';
import { dataIt, durata, etichettaMese, euro, numeroIt } from '../../core/formati';
import { CanoneReport, FormatoPdf, ReportCliente, StatoFatturazione } from '../../core/modelli';
import { PeriodiService } from '../../core/periodi.service';
import { numero } from '../anagrafiche/modali';
import { avvisoTotaleCambiato, badgeFatturazione, dettaglioFattura } from './fatturazione';

/**
 * Report di un cliente per un mese: dettaglio per indirizzo e data, riepiloghi per attività e dipendente, totali;
 * PDF (dettagliato o sintetico) da scaricare o condividere; stato di fatturazione (solo a mese chiuso).
 */
@Component({
  selector: 'app-report-cliente',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonBackButton, IonTitle, IonContent, IonCard, IonCardHeader, IonCardTitle,
    IonCardSubtitle, IonCardContent, IonList, IonItem, IonLabel, IonNote, IonBadge, IonButton, IonIcon, IonSegment,
    IonSegmentButton, IonToggle, IonSelect, IonSelectOption, IonInput, IonText,
  ],
  styles: `
    .colonne { display: grid; grid-template-columns: 1fr; }
    @media (min-width: 992px) { .colonne { grid-template-columns: 3fr 2fr; align-items: start; } }
    .intervento { border-top: 1px solid var(--ion-color-step-150, #ddd); padding: 6px 0; font-size: 0.9rem; }
    .intervento p { margin: 2px 0; }
    .voce { display: flex; justify-content: space-between; gap: 8px; }
    .subtotale { text-align: right; font-weight: 600; padding-top: 4px; }
    .totali .voce { padding: 2px 0; }
    .compresa { opacity: 0.6; }
    .totali .forte { font-weight: 700; font-size: 1.05rem; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/mese" text="" /></ion-buttons>
        <ion-title data-testid="titolo-report">{{ report()?.cliente?.nome ?? 'Report' }}</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      @if (report(); as r) {
        <div class="colonne">
          <div>
            <ion-card>
              <ion-card-header>
                <ion-card-subtitle>{{ titoloMese() }}</ion-card-subtitle>
                <ion-card-title>{{ r.cliente.nome }}
                  @if (r.provvisorio) { <ion-badge color="warning" data-testid="provvisorio">PROVVISORIO</ion-badge> }
                </ion-card-title>
              </ion-card-header>
              <ion-card-content>
                @for (s of r.indirizzi; track s.indirizzoId) {
                  <h2 data-testid="sezione-indirizzo">{{ s.etichetta ? s.etichetta + ' · ' : '' }}{{ s.indirizzo }}</h2>
                  @for (i of s.interventi; track i.id) {
                    <div class="intervento" data-testid="intervento-report">
                      <p><strong>{{ dataIt(i.data) }}</strong> · {{ i.dipendente }} · {{ durata(i.minuti) }}</p>
                      @for (a of i.attivita; track $index) {
                        <div class="voce" [class.compresa]="a.compresa"><span>{{ a.attivita }}{{ a.descrizione ? ' (' + a.descrizione + ')' : '' }} {{ durata(a.minuti) }} × {{ euro(a.tariffa) }}/h</span><span>{{ a.compresa ? 'compresa' : euro(a.importo) }}</span></div>
                      }
                      @for (u of i.attrezzature; track $index) {
                        <div class="voce" [class.compresa]="u.compreso"><span>{{ u.attrezzatura }} {{ numeroIt(u.quantita) }} {{ u.unita }} × {{ euro(u.costo) }}</span><span>{{ u.compreso ? 'compresa' : euro(u.importo) }}</span></div>
                      }
                      @if (i.trasferta; as t) {
                        <div class="voce" [class.compresa]="t.compresa"><span>Trasferta {{ t.mezzo }} {{ t.km === null ? '(km mancanti)' : numeroIt(t.km) + ' km' }}</span><span>{{ t.compresa ? 'compresa' : euro(t.importo) }}</span></div>
                      }
                    </div>
                  }
                  <div class="subtotale">Subtotale {{ durata(s.minuti) }} · {{ euro(s.subtotale) }}</div>
                }
              </ion-card-content>
            </ion-card>
          </div>

          <div>
            <ion-card class="totali" data-testid="totali-report">
              <ion-card-content>
                <div class="voce"><span>Ore</span><span>{{ durata(r.minuti) }}</span></div>
                @if (r.canone; as k) {
                  <div class="voce"><span>Canone mensile{{ k.modificato ? ' (modificato)' : '' }}</span><span data-testid="importo-canone">{{ euro(k.importo) }}</span></div>
                  <div class="voce"><span>Extra canone</span><span data-testid="extra-canone">{{ euro(k.extra) }}</span></div>
                } @else {
                  <div class="voce"><span>Manodopera</span><span>{{ euro(r.manodopera) }}</span></div>
                  <div class="voce"><span>Attrezzature e materiali</span><span>{{ euro(r.attrezzature) }}</span></div>
                  <div class="voce"><span>Trasferte</span><span>{{ euro(r.trasferte) }}</span></div>
                }
                <div class="voce forte"><span>Imponibile</span><span data-testid="imponibile">{{ euro(r.imponibile) }}</span></div>
                <div class="voce"><span>IVA {{ numeroIt(r.aliquotaIva) }}%</span><span data-testid="iva">{{ euro(r.iva) }}</span></div>
                <div class="voce forte"><span>Totale</span><span data-testid="totale">{{ euro(r.totale) }}</span></div>
              </ion-card-content>
            </ion-card>

            @if (r.canone; as k) {
              <ion-card data-testid="card-canone">
                <ion-card-header><ion-card-subtitle>Canone</ion-card-subtitle></ion-card-header>
                <ion-card-content>
                  <p>{{ descrizioneCanone({ importoMensile: k.importo, dal: k.dal, al: k.al }) }}</p>
                  <p>Comprende: {{ comprende(k) }}</p>
                  <div class="voce"><span>Valore a consuntivo di quanto compreso</span><span data-testid="valore-compreso">{{ euro(k.valoreConsuntivoCompreso) }}</span></div>
                  <ion-note>Solo per te: non compare nel PDF del cliente.</ion-note>
                  @if (eccessoCanone(); as e) {
                    <ion-text color="warning"><p data-testid="consuntivo-oltre-canone"><ion-icon name="alert-circle-outline" /> {{ testoConsuntivo(e) }}</p></ion-text>
                  }
                  @if (r.statoPeriodo !== 'Chiuso') {
                    <ion-item lines="none">
                      <ion-input label="Importo del canone del mese (€)" labelPlacement="stacked" type="number" inputmode="decimal" min="0" step="0.01"
                        [value]="canoneInput()" (ionInput)="canoneInput.set($event.detail.value ?? '')" data-testid="campo-canone-mese"
                        helperText="Per un rateo o uno sconto; vale solo per questo mese" />
                    </ion-item>
                    <ion-button (click)="salvaCanone()" [disabled]="inCorso() || !canoneValido()" data-testid="salva-canone-mese">Salva canone</ion-button>
                    @if (k.modificato) {
                      <ion-button fill="clear" (click)="ripristinaCanone()" [disabled]="inCorso()" data-testid="ripristina-canone">Ripristina importo del contratto</ion-button>
                    }
                  } @else {
                    <ion-note>Mese chiuso: l'importo del canone non si modifica.</ion-note>
                  }
                </ion-card-content>
              </ion-card>
            }

            <ion-card>
              <ion-card-header><ion-card-subtitle>Ore per attività e per dipendente</ion-card-subtitle></ion-card-header>
              <ion-card-content>
                @for (v of r.perAttivita; track v.voce) { <div class="voce"><span>{{ v.voce }}</span><span>{{ durata(v.minuti) }} · {{ v.compresa ? 'compresa' : euro(v.importo) }}</span></div> }
                <br />
                @for (v of r.perDipendente; track $index) { <div class="voce"><span>{{ v.voce }}</span><span>{{ durata(v.minuti) }}</span></div> }
              </ion-card-content>
            </ion-card>

            <ion-card data-testid="card-pdf">
              <ion-card-header><ion-card-subtitle>PDF</ion-card-subtitle></ion-card-header>
              <ion-card-content>
                <ion-segment [value]="formato()" (ionChange)="formato.set($any($event.detail.value))">
                  <ion-segment-button value="dettagliato" data-testid="formato-dettagliato"><ion-label>Dettagliato</ion-label></ion-segment-button>
                  <ion-segment-button value="sintetico" data-testid="formato-sintetico"><ion-label>Sintetico</ion-label></ion-segment-button>
                </ion-segment>
                @if (formato() === 'dettagliato') {
                  <ion-item lines="none">
                    <ion-toggle [checked]="nascondiTariffe()" (ionChange)="nascondiTariffe.set($event.detail.checked)" data-testid="nascondi-tariffe">Nascondi tariffe</ion-toggle>
                  </ion-item>
                }
                <ion-button (click)="scarica()" [disabled]="inCorso()" data-testid="scarica-pdf"><ion-icon slot="start" name="download-outline" />Scarica</ion-button>
                <ion-button fill="outline" (click)="condividi()" [disabled]="inCorso()" data-testid="condividi-pdf"><ion-icon slot="start" name="share-social-outline" />Condividi</ion-button>
              </ion-card-content>
            </ion-card>

            <ion-card data-testid="card-fatturazione">
              <ion-card-header>
                <ion-card-subtitle>Fatturazione
                  @if (badge(); as b) { <ion-badge [color]="b.colore" data-testid="badge-fatturazione">{{ b.testo }}</ion-badge> }
                </ion-card-subtitle>
              </ion-card-header>
              <ion-card-content>
                @if (r.fatturazione.totaleCambiato) {
                  <ion-text color="danger"><p data-testid="totale-cambiato"><ion-icon name="alert-circle-outline" /> {{ avvisoTotaleCambiato(r.fatturazione, r.totale) }}</p></ion-text>
                }
                @if (r.statoPeriodo !== 'Chiuso') {
                  <ion-note data-testid="chiudi-prima">Chiudi il mese per registrare la fattura.</ion-note>
                } @else {
                  @if (dettaglioFattura(r.fatturazione); as d) { <p>{{ d }}</p> }
                  <ion-list lines="full">
                    <ion-item>
                      <ion-select label="Stato" interface="popover" [value]="stato()" (ionChange)="stato.set($event.detail.value)" data-testid="stato-fatturazione">
                        <ion-select-option value="DaFatturare">Da fatturare</ion-select-option>
                        <ion-select-option value="Fatturato">Fatturato</ion-select-option>
                        <ion-select-option value="NonDaFatturare">Non da fatturare</ion-select-option>
                      </ion-select>
                    </ion-item>
                    @if (stato() === 'Fatturato') {
                      <ion-item><ion-input label="Numero fattura" labelPlacement="stacked" [maxlength]="30" [value]="numero()" (ionInput)="numero.set($event.detail.value ?? '')" data-testid="numero-fattura" /></ion-item>
                      <ion-item><ion-input label="Data fattura" labelPlacement="stacked" type="date" [value]="dataFattura()" (ionInput)="dataFattura.set($event.detail.value ?? '')" data-testid="data-fattura" /></ion-item>
                    }
                    <ion-item><ion-input label="Note" labelPlacement="stacked" [maxlength]="500" [value]="note()" (ionInput)="note.set($event.detail.value ?? '')" data-testid="note-fatturazione" /></ion-item>
                  </ion-list>
                  <ion-button (click)="salvaFatturazione()" [disabled]="inCorso() || !fatturazioneValida()" data-testid="salva-fatturazione">Salva</ion-button>
                }
              </ion-card-content>
            </ion-card>
          </div>
        </div>
      } @else if (errore()) {
        <p class="ion-padding"><ion-note>{{ errore() }}</ion-note></p>
      }
    </ion-content>`,
})
export class ReportClientePage implements ViewWillEnter {
  private readonly api = inject(PeriodiService);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastController);

  readonly durata = durata;
  readonly euro = euro;
  readonly numeroIt = numeroIt;
  readonly dataIt = dataIt;
  readonly avvisoTotaleCambiato = avvisoTotaleCambiato;
  readonly dettaglioFattura = dettaglioFattura;
  readonly descrizioneCanone = descrizioneCanone;
  readonly testoConsuntivo = testoConsuntivoOltreCanone;

  readonly anno = signal(0);
  readonly mese = signal(0);
  readonly clienteId = signal(0);
  readonly report = signal<ReportCliente | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly formato = signal<FormatoPdf>('dettagliato');
  readonly nascondiTariffe = signal(false);
  readonly stato = signal<StatoFatturazione>('DaFatturare');
  readonly numero = signal('');
  readonly dataFattura = signal('');
  readonly note = signal('');
  readonly canoneInput = signal<string | number>('');

  readonly titoloMese = computed(() => (this.anno() ? etichettaMese(this.anno(), this.mese()) : ''));
  readonly badge = computed(() => {
    const r = this.report();
    return r ? badgeFatturazione(r.fatturazione, r.statoPeriodo) : null;
  });
  /** Di quanto il consuntivo di quanto compreso supera il canone (null se non lo supera). */
  readonly eccessoCanone = computed(() => {
    const k = this.report()?.canone;
    return k ? eccessoConsuntivo({ canone: k.importo, valoreConsuntivoCompreso: k.valoreConsuntivoCompreso }) : null;
  });
  readonly canoneValido = computed(() => (numero(this.canoneInput()) ?? -1) >= 0);
  readonly fatturazioneValida = computed(() => this.stato() !== 'Fatturato' || (!!this.numero().trim() && !!this.dataFattura()));

  constructor() {
    addIcons({ downloadOutline, shareSocialOutline, alertCircleOutline });
  }

  ionViewWillEnter() {
    const q = this.route.snapshot.queryParamMap;
    this.clienteId.set(Number(this.route.snapshot.paramMap.get('clienteId')));
    this.anno.set(Number(q.get('anno')));
    this.mese.set(Number(q.get('mese')));
    void this.carica();
  }

  async carica() {
    try {
      const r = await this.api.report(this.anno(), this.mese(), this.clienteId());
      this.report.set(r);
      this.stato.set(r.fatturazione.stato);
      this.numero.set(r.fatturazione.numeroFattura ?? '');
      this.dataFattura.set(r.fatturazione.dataFattura ?? '');
      this.note.set(r.fatturazione.note ?? '');
      this.canoneInput.set(r.canone?.importo ?? '');
    } catch (e) {
      this.report.set(null);
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private pdf() {
    return this.api.pdf(this.anno(), this.mese(), this.clienteId(), this.formato(), this.formato() === 'dettagliato' && this.nascondiTariffe());
  }

  async scarica() {
    await this.conAttesa(async () => scaricaFile(await this.pdf()));
  }

  /** Condivisione di sistema con il PDF allegato (WhatsApp, email…); dove non c'è, il PDF si scarica. */
  async condividi() {
    await this.conAttesa(async () => {
      const esito = await condividiFile(await this.pdf(), `Rapportino ${this.titoloMese()} · ${this.report()?.cliente.nome ?? ''}`);
      if (esito === 'scaricato') await this.avvisa('Condivisione non disponibile: PDF scaricato', 'medium');
    });
  }

  /** "Tosatura prato, Pulizia aiuole · trasferte". */
  comprende(k: CanoneReport) {
    const voci = [k.attivitaComprese.join(', '), k.comprendeTrasferte ? 'trasferte' : '', k.comprendeAttrezzature ? 'attrezzature e materiali' : '']
      .filter(Boolean);
    return voci.length ? voci.join(' · ') : 'nulla';
  }

  salvaCanone() { return this.impostaCanone(numero(this.canoneInput())); }

  ripristinaCanone() { return this.impostaCanone(null); }

  private async impostaCanone(importo: number | null) {
    await this.conAttesa(async () => {
      await this.api.canone(this.anno(), this.mese(), this.clienteId(), importo);
      await this.avvisa(importo === null ? 'Importo del contratto ripristinato' : 'Canone del mese salvato', 'success');
      await this.carica();
    });
  }

  async salvaFatturazione() {
    await this.conAttesa(async () => {
      const fatturato = this.stato() === 'Fatturato';
      await this.api.fatturazione(this.anno(), this.mese(), this.clienteId(), {
        stato: this.stato(),
        numeroFattura: fatturato ? this.numero().trim() : null,
        dataFattura: fatturato ? this.dataFattura() : null,
        note: this.note().trim() || null,
      });
      await this.avvisa('Fatturazione salvata', 'success');
      await this.carica();
    });
  }

  private async conAttesa(azione: () => Promise<void>) {
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color });
    await t.present();
  }
}

import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import { PagamentiService, type ModalitaPagamento } from '../../core/pagamenti.service';
import { PreventiviService } from '../../core/preventivi.service';
import {
  ScadenzarioService,
  type ElencoScadenze,
  type FiltroScadenze,
  type Verso,
  type VoceScadenza,
} from '../../core/scadenzario.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';

import { PrevisioneCassaComponent } from './previsione-cassa.component';
import { ScadenzaPannelloComponent } from './scadenza-pannello.component';

type Vista = 'incassare' | 'pagare' | 'scadute' | 'previsione';

const DIMENSIONE = 50;

/** Chi deve pagare, chi va pagato e quanto resta in cassa. */
@Component({
  selector: 'app-scadenzario',
  imports: [
    FormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonBadge,
    IonText,
    CampoRicercaComponent,
    PrevisioneCassaComponent,
    ScadenzaPannelloComponent,
  ],
  template: `
    <ion-content class="ion-padding">
      <h1>Scadenzario</h1>
      <p>
        <a routerLink="/gestione/fatture-fornitori" data-testid="vai-fatture-fornitori">Fatture dei fornitori</a>
      </p>
      <nav class="viste" aria-label="Viste">
        @for (v of viste; track v[0]) {
          <ion-button
            size="small"
            [fill]="vista() === v[0] ? 'solid' : 'outline'"
            (click)="mostra(v[0])"
            [attr.aria-pressed]="vista() === v[0]"
            [attr.data-testid]="'vista-' + v[0]"
            >{{ v[1] }}</ion-button
          >
        }
      </nav>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (vista() === 'previsione') {
        <app-previsione-cassa />
      } @else {
        <div class="riga">
          <label>
            Cerca
            <input type="search" [(ngModel)]="q" (change)="daCapo()" data-testid="cerca" />
          </label>
          @if (vista() !== 'scadute') {
            <label>
              Stato
              <select [(ngModel)]="stato" (change)="daCapo()" data-testid="filtro-stato">
                <option value="Aperte">Aperte</option>
                <option value="Saldate">Saldate</option>
                <option value="Tutte">Tutte</option>
              </select>
            </label>
          }
          <label>
            Modalità
            <select [(ngModel)]="modalitaId" (change)="daCapo()" data-testid="filtro-modalita">
              <option [ngValue]="null">Tutte</option>
              @for (m of modalita(); track m.id) {
                <option [ngValue]="m.id">{{ m.nome }}{{ m.attivo ? '' : ' (disattivata)' }}</option>
              }
            </select>
          </label>
          <ion-button size="small" fill="outline" (click)="nuova.set(!nuova())" data-testid="nuova-scadenza"
            >Nuova scadenza</ion-button
          >
        </div>

        @if (nuova()) {
          <form class="riga nuova" (ngSubmit)="crea()">
            <label>
              Tipo
              <select name="verso" [(ngModel)]="form.verso" data-testid="nuova-verso">
                <option value="Pagamento">Da pagare</option>
                <option value="Incasso">Da incassare</option>
              </select>
            </label>
            <label>
              Descrizione
              <input
                name="descrizione"
                maxlength="200"
                [(ngModel)]="form.descrizione"
                data-testid="nuova-descrizione"
              />
            </label>
            <label>
              Scadenza
              <input type="date" name="data" [(ngModel)]="form.data" data-testid="nuova-data" />
            </label>
            <label>
              Importo
              <input name="importo" inputmode="decimal" [(ngModel)]="form.importo" data-testid="nuova-importo" />
            </label>
            <label>
              Ripeti ogni mese fino al
              <input type="date" name="fino" [(ngModel)]="form.fino" data-testid="nuova-fino" />
            </label>
            <app-campo-ricerca
              etichetta="Cliente o fornitore (facoltativo)"
              [cerca]="cercaSoggetto"
              [ngModel]="soggetto()"
              name="soggetto"
              (scelta)="soggetto.set($event)"
            />
            <ion-button type="submit" size="small" data-testid="salva-nuova">Salva</ion-button>
          </form>
        }

        @if (dati(); as d) {
          <p data-testid="totali">
            Residuo <strong>{{ euro(d.totaleResiduo) }}</strong>, di cui scaduto
            <strong>{{ euro(d.totaleScaduto) }}</strong>
          </p>
          @if (d.elementi.length) {
            <ul class="scadenze">
              @for (s of d.elementi; track s.id) {
                <li data-testid="scadenza" [class.scaduta]="s.scaduta">
                  <div class="testata">
                    <span class="quando">{{ giorno(s.data) }}</span>
                    <span class="cosa">
                      <strong>{{ s.soggetto ?? s.descrizione }}</strong>
                      @if (s.soggetto) {
                        <span>{{ s.descrizione }}</span>
                      }
                      @if (s.modalita) {
                        <small data-testid="modalita">{{ s.modalita }}</small>
                      }
                      @if (s.sollecitataIl) {
                        <small>Sollecitata il {{ giorno(s.sollecitataIl) }}</small>
                      }
                    </span>
                    @if (s.scaduta) {
                      <ion-badge color="danger">Scaduta</ion-badge>
                    }
                    @if (vista() === 'scadute') {
                      <ion-badge color="medium">{{ s.verso === 'Incasso' ? 'Da incassare' : 'Da pagare' }}</ion-badge>
                    }
                    <span class="importi">
                      <strong data-testid="residuo">{{ euro(s.residuo) }}</strong>
                      @if (s.pagato) {
                        <small>di {{ euro(s.importo) }}</small>
                      }
                    </span>
                    @if (s.scaduta && s.verso === 'Incasso' && s.residuo > 0) {
                      <ion-button size="small" fill="outline" (click)="sollecita(s)" data-testid="sollecita"
                        >Sollecita</ion-button
                      >
                    }
                    <ion-button
                      size="small"
                      fill="clear"
                      (click)="apri(s.id)"
                      [attr.aria-expanded]="aperta() === s.id"
                      data-testid="apri"
                      >{{
                        aperta() === s.id
                          ? 'Chiudi'
                          : s.residuo === 0
                            ? 'Dettagli'
                            : s.verso === 'Incasso'
                              ? 'Incassa'
                              : 'Paga'
                      }}</ion-button
                    >
                  </div>
                  @if (aperta() === s.id) {
                    <app-scadenza-pannello [scadenzaId]="s.id" (cambiata)="carica()" (eliminata)="eliminata()" />
                  }
                </li>
              }
            </ul>
          } @else {
            <p data-testid="nessuno">Nessuna scadenza.</p>
          }
          @if (pagine() > 1) {
            <nav class="riga" aria-label="Pagine">
              <ion-button fill="clear" [disabled]="pagina() <= 1" (click)="vai(pagina() - 1)">Precedente</ion-button>
              <span>Pagina {{ pagina() }} di {{ pagine() }}</span>
              <ion-button fill="clear" [disabled]="pagina() >= pagine()" (click)="vai(pagina() + 1)"
                >Successiva</ion-button
              >
            </nav>
          }
        }

        <h2>Registro di incassi e pagamenti</h2>
        <div class="riga">
          <label>Dal <input type="date" [(ngModel)]="dal" data-testid="registro-dal" /></label>
          <label>Al <input type="date" [(ngModel)]="al" data-testid="registro-al" /></label>
          <ion-button size="small" fill="outline" (click)="esporta()" data-testid="esporta">Scarica Excel</ion-button>
        </div>
      }
    </ion-content>
  `,
  styles: `
    .viste,
    .riga {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 8px 16px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .nuova {
      margin-top: 12px;
    }
    .scadenze {
      list-style: none;
      padding: 0;
    }
    .scadenze li {
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      padding: 8px 0;
    }
    li.scaduta {
      border-inline-start: 4px solid var(--ion-color-danger);
      padding-inline-start: 8px;
    }
    .testata {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px 12px;
    }
    .cosa {
      display: flex;
      flex-direction: column;
      flex: 1 1 200px;
      min-width: 0;
      overflow-wrap: anywhere;
    }
    .importi {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class ScadenzarioPage implements OnInit, ViewWillEnter {
  private readonly api = inject(ScadenzarioService);
  private readonly soggetti = inject(SoggettiService);
  private readonly preventivi = inject(PreventiviService);
  private readonly pagamenti = inject(PagamentiService);
  readonly modalita = signal<ModalitaPagamento[]>([]);
  modalitaId: number | null = null;

  readonly viste: [Vista, string][] = [
    ['incassare', 'Da incassare'],
    ['pagare', 'Da pagare'],
    ['scadute', 'Scadute'],
    ['previsione', 'Previsione'],
  ];
  readonly vista = signal<Vista>('incassare');
  readonly dati = signal<ElencoScadenze | null>(null);
  readonly pagina = signal(1);
  readonly pagine = computed(() => Math.max(1, Math.ceil((this.dati()?.totale ?? 0) / DIMENSIONE)));
  readonly aperta = signal<number | null>(null);
  readonly nuova = signal(false);
  readonly soggetto = signal<Voce | null>(null);
  readonly errore = signal('');
  readonly euro = euro;
  readonly giorno = dataIt;

  q = '';
  stato: 'Aperte' | 'Saldate' | 'Tutte' = 'Aperte';
  dal = `${oggiIso().slice(0, 8)}01`;
  al = oggiIso();
  form = this.formVuoto();

  /** Scarta le risposte superate da una richiesta più recente. */
  private richiesta = 0;

  /** Clienti e fornitori: la ricerca dei clienti non basta per un fornitore. */
  readonly cercaSoggetto = async (q: string): Promise<Voce[]> => {
    const [clienti, fornitori] = await Promise.all([this.preventivi.cercaClienti(q), this.soggetti.cercaFornitori(q)]);
    const voci = new Map([...clienti, ...fornitori].map((s) => [s.id, s.nomeCompleto]));
    return [...voci].map(([id, etichetta]) => ({ id, etichetta }));
  };

  ngOnInit(): void {
    void this.carica();
    void this.caricaModalita();
  }

  private async caricaModalita(): Promise<void> {
    try {
      this.modalita.set(await this.pagamenti.tutteLeModalita());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  ionViewWillEnter(): void {
    void this.carica();
  }

  mostra(v: Vista): void {
    this.vista.set(v);
    this.daCapo();
  }
  daCapo(): void {
    this.pagina.set(1);
    this.aperta.set(null);
    this.dati.set(null);
    void this.carica();
  }
  vai(pagina: number): void {
    this.pagina.set(pagina);
    this.aperta.set(null);
    void this.carica();
  }
  apri(id: number): void {
    this.aperta.set(this.aperta() === id ? null : id);
  }
  eliminata(): void {
    this.aperta.set(null);
    void this.carica();
  }

  async carica(): Promise<void> {
    const vista = this.vista();
    if (vista === 'previsione') return;
    const filtro: FiltroScadenze = { q: this.q.trim(), pagina: this.pagina(), dimensione: DIMENSIONE };
    if (vista === 'scadute') filtro.stato = 'Scadute';
    else {
      filtro.verso = vista === 'incassare' ? 'Incasso' : 'Pagamento';
      filtro.stato = this.stato;
    }
    if (this.modalitaId !== null) filtro.modalitaId = this.modalitaId;
    const richiesta = ++this.richiesta;
    this.errore.set('');
    try {
      const dati = await this.api.elenco(filtro);
      if (richiesta === this.richiesta) this.dati.set(dati);
    } catch (e) {
      if (richiesta === this.richiesta) this.errore.set(messaggioErroreApi(e));
    }
  }

  async crea(): Promise<void> {
    const importo = numero(this.form.importo);
    if (!importo || !this.form.data || !this.form.descrizione.trim()) {
      this.errore.set('Indica descrizione, scadenza e importo');
      return;
    }
    this.errore.set('');
    try {
      await this.api.crea({
        verso: this.form.verso,
        descrizione: this.form.descrizione,
        data: this.form.data,
        importo,
        soggettoId: this.soggetto()?.id ?? null,
        note: null,
        ripetiFino: this.form.fino || null,
      });
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return;
    }
    this.form = this.formVuoto();
    this.soggetto.set(null);
    this.nuova.set(false);
    await this.carica();
  }

  /** Registra la data e apre il programma di posta con il testo pronto. */
  async sollecita(s: VoceScadenza): Promise<void> {
    this.errore.set('');
    try {
      const x = await this.api.sollecita(s.id);
      this.apriPosta(
        `mailto:${encodeURIComponent(x.destinatario ?? '')}?subject=${encodeURIComponent(x.oggetto)}&body=${encodeURIComponent(x.testo)}`,
      );
      await this.carica();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  apriPosta(indirizzo: string): void {
    window.location.href = indirizzo;
  }

  async esporta(): Promise<void> {
    this.errore.set('');
    try {
      scaricaFile(await this.api.registro(this.dal, this.al));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private formVuoto() {
    return { verso: 'Pagamento' as Verso, descrizione: '', data: '', importo: '', fino: '' };
  }
}

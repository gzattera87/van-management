import {
  CdkDrag,
  CdkDragHandle,
  CdkDropList,
  CdkDropListGroup,
  moveItemInArray,
  transferArrayItem,
} from '@angular/cdk/drag-drop';
import type { CdkDragDrop } from '@angular/cdk/drag-drop';
import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  type OnInit,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, type ViewWillEnter, type ViewWillLeave } from '@ionic/angular';

import { dataIt, euro } from '../../core/formati';
import { ListiniService } from '../../core/listini.service';
import type { TipoLavorazione } from '../../core/modelli';
import { PagamentiService, proposto } from '../../core/pagamenti.service';
import { etichettaNumero, PreventiviService, type Aliquota, type Preventivo } from '../../core/preventivi.service';
import {
  fotografa,
  rigaDaProposta,
  rigaVuota,
  righeSenzaCosto,
  riportaSalvato,
  sezioneVuota,
  sezioniDa,
  sposta,
  testataDa,
  type RigaEditor,
  type SezioneEditor,
  type Testata,
} from '../../core/preventivo-editor';
import { SalvataggioAutomatico } from '../../core/salvataggio-automatico';
import { SoggettiService } from '../../core/soggetti.service';
import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { chiediRicalcolo, SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { SceltaPagamentoComponent } from '../../shared/scelta-pagamento.component';
import { PesoAllestimentoComponent } from '../../shared/peso-allestimento.component';
import { Scheda } from '../../shared/scheda';

import { PreventivoAzioniComponent } from './preventivo-azioni.component';

/** I campi percorsi da Invio, nell'ordine. */
const SEQUENZA = ['quantita', 'prezzo', 'sconto'];

/**
 * Editor del preventivo, pensato per la tastiera: l'ultima riga è sempre vuota, Invio passa a quantità, prezzo, sconto
 * e alla riga nuova; Ctrl+Invio aggiunge una sezione; Alt+frecce spostano la riga. Si salva da solo.
 */
@Component({
  selector: 'app-preventivo',
  imports: [
    FormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonText,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    CdkDragHandle,
    CampoRicercaComponent,
    PreventivoAzioniComponent,
    SceltaListinoComponent,
    SceltaPagamentoComponent,
    PesoAllestimentoComponent,
  ],
  templateUrl: './preventivo.page.html',
  styleUrl: './preventivo.page.scss',
  host: { '(window:beforeunload)': 'uscita($event)' },
})
export class PreventivoPage extends Scheda implements OnInit, ViewWillEnter, ViewWillLeave {
  private readonly api = inject(PreventiviService);
  private readonly apiVeicoli = inject(VeicoliService);
  private readonly soggetti = inject(SoggettiService);
  private readonly listini = inject(ListiniService);
  private readonly pagamenti = inject(PagamentiService);
  /** Da mandare al prossimo salvataggio: l'utente ha chiesto i prezzi del nuovo listino. */
  private ricalcola = false;
  /** Vero dopo che si è lasciata la pagina: al primo ingresso legge già ngOnInit. */
  private lasciata = false;
  private readonly pagina = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly id = input.required<string>();
  readonly p = signal<Preventivo | null>(null);
  readonly testata = signal<Testata | null>(null);
  readonly sezioni = signal<SezioneEditor[]>([]);
  readonly cliente = signal<Voce | null>(null);
  readonly veicoli = signal<Veicolo[]>([]);
  readonly aliquote = signal<Aliquota[]>([]);
  private lavorazioni: TipoLavorazione[] = [];

  readonly salvataggio = new SalvataggioAutomatico(() => this.salva());
  readonly bozza = computed(() => this.p()?.stato === 'Bozza');
  readonly senzaCosto = computed(() => righeSenzaCosto(this.sezioni()));

  readonly euro = euro;
  readonly data = dataIt;
  readonly numero = etichettaNumero;

  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.api.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  /** Articoli (id positivo) e lavorazioni (id negativo) nello stesso elenco. */
  readonly cercaVoce = async (q: string): Promise<Voce[]> => {
    const testo = q.toLowerCase();
    const articoli = await this.api.cercaArticoli(q, this.testata()!.listinoId);
    return [
      ...articoli.map((a) => ({
        id: a.id,
        etichetta: `${a.codice} · ${a.descrizione} · ${euro(a.prezzo ?? a.prezzoListino)}`,
      })),
      ...this.lavorazioni
        .filter((l) => l.nome.toLowerCase().includes(testo))
        .map((l) => ({ id: -l.id, etichetta: `Manodopera · ${l.nome} · ${euro(l.tariffaOraria)}/h` })),
    ];
  };

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => {
      const [p, lavorazioni, aliquote] = await Promise.all([
        this.api.preventivo(Number(this.id())),
        this.api.lavorazioni(),
        this.api.aliquote(),
      ]);
      this.lavorazioni = lavorazioni;
      this.aliquote.set(aliquote);
      await this.mostra(p);
      // Preventivo appena creato: il cursore è già sulla prima riga.
      if (p.stato === 'Bozza' && !p.sezioni.length) setTimeout(() => this.alNuovo(this.sezioni()[0]), 350);
    });
  }

  ionViewWillEnter(): void {
    // La pagina resta in memoria: tornandoci si rilegge, se non ci sono modifiche in sospeso.
    const p = this.p();
    if (this.lasciata && p && !this.salvataggio.daSalvare) void this.ricarica();
  }

  ionViewWillLeave(): void {
    this.lasciata = true;
    void this.salvataggio.subito();
  }

  uscita(e: Event): void {
    if (this.salvataggio.daSalvare) e.preventDefault();
  }

  async ricarica(): Promise<void> {
    this.ricalcola = false;
    await this.esegui(async () => {
      const p = await this.api.preventivo(Number(this.id()));
      this.salvataggio.azzera();
      await this.mostra(p);
    });
  }

  async mostra(p: Preventivo): Promise<void> {
    this.p.set(p);
    this.testata.set(testataDa(p));
    this.sezioni.set(sezioniDa(p));
    this.cliente.set({ id: p.soggettoId, etichetta: p.soggetto });
    await this.caricaVeicoli(p.soggettoId);
  }

  private async caricaVeicoli(soggettoId: number): Promise<void> {
    this.veicoli.set(await this.apiVeicoli.delSoggetto(soggettoId));
  }

  private async salva(): Promise<void> {
    const attuale = this.p()!;
    const sezioni = this.sezioni();
    const ricalcola = this.ricalcola;
    const inviato = fotografa(this.testata()!, sezioni, attuale.xmin, ricalcola);
    this.ricalcola = false;
    let salvato: Preventivo;
    try {
      salvato = await this.api.salva(attuale.id, inviato.richiesta);
    } catch (e) {
      this.ricalcola ||= ricalcola;
      throw e;
    }
    riportaSalvato(this.sezioni(), inviato, salvato);
    this.p.set(salvato);
    this.aggiorna();
  }

  /** Le righe si modificano sul posto: un nuovo elenco fa ridisegnare la pagina. */
  private aggiorna(): void {
    this.sezioni.update((s) => [...s]);
  }

  modificato(): void {
    this.aggiorna();
    this.salvataggio.modificato();
  }

  readonly salvaSubito = (): ReturnType<SalvataggioAutomatico['subito']> => this.salvataggio.subito();

  async scegliCliente(v: Voce | null): Promise<void> {
    const t = this.testata()!;
    if (!v || v.id === t.soggettoId) return;
    t.soggettoId = v.id;
    t.veicoloId = null;
    this.cliente.set(v);
    this.modificato();
    await this.esegui(async () => {
      await this.caricaVeicoli(v.id);
      // Si propongono il listino e il pagamento del nuovo cliente.
      const s = await this.soggetti.soggetto(v.id);
      await this.proponiPagamento(s.condizioneVenditaId, s.modalitaVenditaId);
      await this.cambiaListino(await this.listini.proposto(s.listinoId));
    });
  }

  private async proponiPagamento(condizione: number | null, modalita: number | null): Promise<void> {
    const [condizioni, tutte] = await Promise.all([
      this.pagamenti.tutteLeCondizioni(),
      this.pagamenti.tutteLeModalita(),
    ]);
    const t = this.testata()!;
    t.condizionePagamentoId = proposto(condizioni, condizione);
    t.modalitaPagamentoId = proposto(tutte, modalita);
    this.modificato();
  }

  /** Se ci sono righe da articolo chiede se ricalcolarne i prezzi; altrimenti vale per le righe che si aggiungono. */
  async cambiaListino(listinoId: number | null): Promise<void> {
    const t = this.testata()!;
    if (listinoId === t.listinoId) return;
    const conArticoli = this.sezioni().some((s) => s.righe.some((r) => r.tipo === 'Articolo'));
    const ricalcola = conArticoli && (await chiediRicalcolo(this.alert));
    t.listinoId = listinoId;
    this.ricalcola = ricalcola;
    this.modificato();
  }

  // --- Righe ---

  async scegliVoce(sezione: SezioneEditor, voce: Voce | null): Promise<void> {
    if (!voce) return;
    await this.esegui(async () => {
      const proposta = await this.api.proposta(
        voce.id > 0 ? { articoloId: voce.id } : { tipoLavorazioneId: -voce.id },
        this.testata()!.listinoId,
      );
      this.aggiungi(sezione, rigaDaProposta(proposta), 'quantita');
    });
  }

  rigaLibera(sezione: SezioneEditor, testo: string): void {
    const riga = rigaVuota('Libera', testo);
    riga.aliquotaIvaId = this.aliquote().find((a) => a.predefinita)?.id ?? null;
    this.aggiungi(sezione, riga, testo ? 'quantita' : 'descrizione');
  }

  nota(sezione: SezioneEditor): void {
    this.aggiungi(sezione, rigaVuota('Nota'), 'descrizione');
  }

  private aggiungi(sezione: SezioneEditor, riga: RigaEditor, campo: string): void {
    sezione.righe.push(riga);
    // Una riga libera o una nota senza testo non si può salvare: si aspetta che venga scritta.
    if (riga.descrizione) this.modificato();
    else this.aggiorna();
    this.fuoco(`[data-riga="${riga.chiave}"][data-campo="${campo}"]`);
  }

  togliRiga(sezione: SezioneEditor, indice: number): void {
    sezione.righe.splice(indice, 1);
    this.modificato();
    this.alNuovo(sezione);
  }

  invio(e: Event, sezione: SezioneEditor, riga: RigaEditor, campo: string): void {
    const tasto = e as KeyboardEvent;
    if (tasto.ctrlKey || tasto.metaKey) return; // Ctrl+Invio: sezione nuova, gestito sull'editor
    e.preventDefault();
    const prossimo = SEQUENZA[SEQUENZA.indexOf(campo) + 1];
    // I campi esistono già: il cursore si sposta subito, anche se si preme Invio più in fretta del ridisegno.
    this.metti(
      prossimo ? `[data-riga="${riga.chiave}"][data-campo="${prossimo}"]` : `[data-nuova="${sezione.chiave}"] input`,
    );
  }

  muovi(e: Event, sezione: SezioneEditor, indice: number, verso: -1 | 1): void {
    e.preventDefault();
    const campo = (e.target as HTMLElement).dataset['campo'];
    const riga = sezione.righe[indice];
    if (!sposta(sezione.righe, indice, verso)) return;
    this.modificato();
    if (campo) this.fuoco(`[data-riga="${riga.chiave}"][data-campo="${campo}"]`);
  }

  trascinata(e: CdkDragDrop<SezioneEditor>): void {
    if (e.previousContainer === e.container) {
      moveItemInArray(e.container.data.righe, e.previousIndex, e.currentIndex);
    } else {
      transferArrayItem(e.previousContainer.data.righe, e.container.data.righe, e.previousIndex, e.currentIndex);
    }
    this.modificato();
  }

  // --- Sezioni ---

  nuovaSezione(e?: Event): void {
    e?.preventDefault();
    if (!this.bozza() || this.testata()!.rapido) return;
    const sezione = sezioneVuota();
    this.sezioni.update((s) => [...s, sezione]);
    this.fuoco(`[data-sezione="${sezione.chiave}"]`);
  }

  async togliSezione(indice: number): Promise<void> {
    const sezione = this.sezioni()[indice];
    if (sezione.righe.length && !(await this.conferma('Eliminare la sezione con le sue righe?'))) return;
    this.sezioni.update((s) => {
      const resto = s.filter((x) => x !== sezione);
      return resto.length ? resto : [sezioneVuota()];
    });
    this.salvataggio.modificato();
  }

  muoviSezione(indice: number, verso: -1 | 1): void {
    if (sposta(this.sezioni(), indice, verso)) this.modificato();
  }

  private alNuovo(sezione: SezioneEditor): void {
    this.fuoco(`[data-nuova="${sezione.chiave}"] input`);
  }

  /** Sposta il cursore dopo che la pagina si è ridisegnata: serve per i campi appena creati o spostati. */
  private fuoco(selettore: string): void {
    // Il microtask: ngModel scrive il valore nel campo dopo il disegno, e la selezione deve venire dopo,
    // altrimenti ciò che si digita si accoda al valore proposto invece di sostituirlo.
    afterNextRender(() => queueMicrotask(() => this.metti(selettore)), { injector: this.injector });
  }

  private metti(selettore: string): void {
    const campo = this.pagina.nativeElement.querySelector<HTMLInputElement>(selettore);
    campo?.focus();
    campo?.select?.();
  }
}

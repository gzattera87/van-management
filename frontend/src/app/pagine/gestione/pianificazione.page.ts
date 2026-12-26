import { CdkDrag, CdkDropList, CdkDropListGroup, type CdkDragDrop } from '@angular/cdk/drag-drop';
import { DestroyRef, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { dataIt, oggiIso } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import {
  ETICHETTA_MOTIVO,
  ETICHETTA_SEGNALAZIONE,
  PianificazioneService,
  etichettaGiorno,
  etichettaLavoro,
  etichettaMese,
  etichettaPersona,
  giorniMese,
  giorniSettimana,
  lunediDi,
  primoDelMese,
  spostaGiorni,
  type FaseDaPianificare,
  type LavoroPianificato,
  type Occupazione,
  type Posti,
  type Proposta,
  type Simulazione,
} from '../../core/pianificazione.service';
import { Scheda } from '../../shared/scheda';

import { PianificazioneLavoroComponent, type Bozza } from './pianificazione-lavoro.component';

/** Sotto questa larghezza la griglia non ci sta: si passa all'elenco per giorno. */
const SCHERMO_LARGO = '(min-width: 900px)';
/** Sul tocco il trascinamento parte dopo una pressione prolungata, così lo scorrimento non sposta nulla. */
const RITARDO = { touch: 300, mouse: 0 };

type Trascinato = { lavoro: LavoroPianificato } | { fase: FaseDaPianificare };
interface Cella {
  data: string;
  dipendenteId: number;
}

/**
 * Pianificazione (Amministratore e Ufficio). Settimana: griglia persone × giorni con trascinamento (elenco per giorno
 * sul telefono), colonna "Da pianificare" e simulazione in anteprima. Mese: occupazione e posti in officina.
 */
@Component({
  selector: 'app-pianificazione',
  imports: [
    CdkDrag,
    CdkDropList,
    CdkDropListGroup,
    RouterLink,
    IonContent,
    IonButton,
    IonBadge,
    IonText,
    PianificazioneLavoroComponent,
  ],
  templateUrl: './pianificazione.page.html',
  styleUrl: './pianificazione.page.scss',
})
export class PianificazionePage extends Scheda implements ViewWillEnter {
  private readonly api = inject(PianificazioneService);

  readonly formato = formatoMinuti;
  readonly giornoBreve = etichettaGiorno;
  readonly nomeMese = etichettaMese;
  readonly titolo = etichettaLavoro;
  readonly data = dataIt;
  readonly segnalazioni = ETICHETTA_SEGNALAZIONE;
  readonly motivi = ETICHETTA_MOTIVO;
  readonly ritardo = RITARDO;
  readonly oggi = oggiIso();
  /** La colonna "Da pianificare" è solo un punto di partenza: non ci si lascia nulla. */
  readonly nessuno = (): boolean => false;

  readonly largo = signal(true);
  readonly vista = signal<'settimana' | 'mese'>('settimana');
  readonly lunedi = signal(lunediDi(this.oggi));
  readonly mese = signal(primoDelMese(this.oggi));
  readonly lavori = signal<LavoroPianificato[]>([]);
  readonly occupazione = signal<Occupazione | null>(null);
  readonly posti = signal<Posti | null>(null);
  readonly daPianificare = signal<FaseDaPianificare[]>([]);
  readonly bozza = signal<Bozza | null>(null);
  readonly simulazione = signal<Simulazione | null>(null);
  /** Indici delle proposte tolte dall'utente. */
  readonly escluse = signal<ReadonlySet<number>>(new Set<number>());

  readonly giorni = computed(() =>
    this.vista() === 'settimana' ? giorniSettimana(this.lunedi()) : giorniMese(this.mese()),
  );
  readonly persone = computed(() => this.occupazione()?.persone ?? []);
  readonly confermabili = computed(() => (this.simulazione()?.proposte ?? []).filter((_, i) => !this.escluse().has(i)));

  private richiesta = 0;
  private trascinamentoFinitoIl = 0;

  /** Dopo un trascinamento il browser può emettere un click: non deve aprire il modulo. */
  fineTrascinamento(): void {
    this.trascinamentoFinitoIl = Date.now();
  }

  tocco(azione: () => void): void {
    if (Date.now() - this.trascinamentoFinitoIl > 300) azione();
  }

  constructor() {
    super();
    const media = window.matchMedia?.(SCHERMO_LARGO);
    if (!media) return;
    this.largo.set(media.matches);
    const cambia = () => this.largo.set(media.matches);
    media.addEventListener('change', cambia);
    inject(DestroyRef).onDestroy(() => media.removeEventListener('change', cambia));
  }

  async ionViewWillEnter(): Promise<void> {
    await this.carica();
  }

  async carica(): Promise<void> {
    const giorni = this.giorni();
    const dal = giorni[0];
    const al = giorni[giorni.length - 1];
    const richiesta = ++this.richiesta;
    await this.esegui(async () => {
      const [lavori, occupazione, posti, daPianificare] = await Promise.all([
        this.api.lavori(dal, al),
        this.api.occupazione(dal, al),
        this.api.posti(dal, al),
        this.api.daPianificare(),
      ]);
      // Si è già cambiato periodo: questa risposta non vale più.
      if (richiesta !== this.richiesta) return;
      this.lavori.set(lavori);
      this.occupazione.set(occupazione);
      this.posti.set(posti);
      this.daPianificare.set(daPianificare);
    });
  }

  async cambiaVista(vista: 'settimana' | 'mese'): Promise<void> {
    this.vista.set(vista);
    this.chiudiPannelli();
    await this.carica();
  }

  async sfoglia(verso: -1 | 0 | 1): Promise<void> {
    if (this.vista() === 'settimana') {
      this.lunedi.set(verso === 0 ? lunediDi(this.oggi) : spostaGiorni(this.lunedi(), verso * 7));
    } else {
      this.mese.set(primoDelMese(verso === 0 ? this.oggi : this.mese(), verso));
    }
    this.chiudiPannelli();
    await this.carica();
  }

  /** Dal mese alla settimana del giorno toccato. */
  async apriSettimana(data: string): Promise<void> {
    this.lunedi.set(lunediDi(data));
    await this.cambiaVista('settimana');
  }

  private chiudiPannelli(): void {
    this.bozza.set(null);
    this.simulazione.set(null);
  }

  nel(data: string, dipendenteId?: number): LavoroPianificato[] {
    return this.lavori().filter(
      (l) => l.data === data && (dipendenteId === undefined || l.dipendenteId === dipendenteId),
    );
  }

  proposteIn(data: string, dipendenteId?: number): { p: Proposta; i: number }[] {
    return (this.simulazione()?.proposte ?? [])
      .map((p, i) => ({ p, i }))
      .filter(({ p }) => p.data === data && (dipendenteId === undefined || p.dipendenteId === dipendenteId));
  }

  nomePersona(id: number): string {
    const persona = this.persone().find((p) => p.id === id);
    return persona ? etichettaPersona(persona) : '';
  }

  lavorativo(data: string): boolean {
    return this.occupazione()?.giorni.find((g) => g.data === data)?.lavorativo ?? true;
  }

  /** "6 h / 8 h", con l'assenza senza il tipo; le proposte non escluse si sommano. */
  carico(data: string, dipendenteId: number): { testo: string; percento: number; superata: boolean; assente: boolean } {
    const p = this.occupazione()
      ?.giorni.find((g) => g.data === data)
      ?.persone.find((x) => x.dipendenteId === dipendenteId);
    if (!p) return { testo: '', percento: 0, superata: false, assente: false };
    const proposti = this.proposteIn(data, dipendenteId)
      .filter(({ i }) => !this.escluse().has(i))
      .reduce((s, { p }) => s + p.minuti, 0);
    const pianificati = p.pianificati + proposti;
    return {
      testo: p.capienza || pianificati ? `${this.formato(pianificati)} / ${this.formato(p.capienza)}` : '',
      percento: p.capienza ? Math.round((pianificati / p.capienza) * 100) : pianificati ? 100 : 0,
      superata: pianificati > p.capienza,
      assente: p.assenza > 0,
    };
  }

  /** Occupazione complessiva del giorno, per la vista mese. */
  totale(data: string): { percento: number; superata: boolean; assenti: number } {
    const persone = this.occupazione()?.giorni.find((g) => g.data === data)?.persone ?? [];
    const capienza = persone.reduce((s, p) => s + p.capienza, 0);
    const pianificati = persone.reduce((s, p) => s + p.pianificati, 0);
    return {
      percento: capienza ? Math.round((pianificati / capienza) * 100) : pianificati ? 100 : 0,
      superata: persone.some((p) => p.pianificati > p.capienza),
      assenti: persone.filter((p) => p.assenza > 0).length,
    };
  }

  postiDel(data: string): { occupati: number; superato: boolean } | null {
    return this.posti()?.posti == null ? null : (this.posti()!.giorni.find((g) => g.data === data) ?? null);
  }

  nuovo(fase: FaseDaPianificare, cella?: Cella): void {
    const data = cella?.data ?? (fase.inizio && fase.inizio > this.oggi ? fase.inizio : this.oggi);
    const dipendenteId = cella?.dipendenteId ?? fase.dipendentePreferitoId ?? this.persone()[0]?.id ?? null;
    const libero =
      dipendenteId === null
        ? 0
        : (() => {
            const p = this.occupazione()
              ?.giorni.find((g) => g.data === data)
              ?.persone.find((x) => x.dipendenteId === dipendenteId);
            return p ? p.capienza - p.pianificati : 0;
          })();
    // Si propone quanto ci sta nella giornata; senza residuo (fase senza ore previste) si scrive a mano.
    const minuti = fase.residui && libero > 0 ? Math.min(fase.residui, libero) : fase.residui;
    this.bozza.set({ fase, lavoro: null, data, dipendenteId, minuti });
  }

  modifica(l: LavoroPianificato): void {
    this.bozza.set({ fase: l, lavoro: l, data: l.data, dipendenteId: l.dipendenteId, minuti: l.minuti });
  }

  async chiudiBozza(salvato: boolean): Promise<void> {
    this.bozza.set(null);
    if (salvato) await this.carica();
  }

  async trascinato(evento: CdkDragDrop<Cella, unknown, Trascinato>): Promise<void> {
    const cella = evento.container.data;
    const cosa = evento.item.data;
    if ('fase' in cosa) {
      this.nuovo(cosa.fase, cella);
      return;
    }
    const l = cosa.lavoro;
    if (l.data === cella.data && l.dipendenteId === cella.dipendenteId) return;
    // Subito al suo posto; se il server rifiuta si ricarica e torna dov'era.
    this.lavori.update((tutti) =>
      tutti.map((x) => (x.id === l.id ? { ...x, data: cella.data, dipendenteId: cella.dipendenteId } : x)),
    );
    const ok = await this.esegui(async () => {
      await this.api.sposta(l, cella.data, cella.dipendenteId);
    });
    const errore = this.errore();
    await this.carica();
    if (!ok) this.errore.set(errore);
  }

  async simula(): Promise<void> {
    this.bozza.set(null);
    await this.esegui(async () => {
      this.escluse.set(new Set());
      this.simulazione.set(await this.api.simula(this.lunedi()));
    });
  }

  commutaProposta(i: number): void {
    this.escluse.update((s) => {
      const nuove = new Set(s);
      if (!nuove.delete(i)) nuove.add(i);
      return nuove;
    });
  }

  annullaSimulazione(): void {
    this.simulazione.set(null);
  }

  async confermaSimulazione(): Promise<void> {
    const ok = await this.esegui(async () => {
      const { creati } = await this.api.conferma(this.confermabili());
      await this.avvisa(creati === 1 ? '1 lavoro pianificato' : `${creati} lavori pianificati`);
    });
    // Se i dati sono cambiati non è stato creato nulla: la proposta non vale più.
    const errore = this.errore();
    this.simulazione.set(null);
    await this.carica();
    if (!ok) this.errore.set(errore);
  }
}

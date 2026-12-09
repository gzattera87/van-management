import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { addIcons } from 'ionicons';
import { add, closeCircleOutline, remove, trashOutline } from 'ionicons/icons';
import {
  AlertController, IonAccordion, IonAccordionGroup, IonBackButton, IonButton, IonButtons, IonContent, IonFooter,
  IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList, IonListHeader, IonNote, IonSearchbar, IonSegment,
  IonSegmentButton, IonSelect, IonSelectOption, IonText, IonTextarea, IonTitle, IonToolbar, NavController,
  ToastController, ViewWillEnter,
} from '@ionic/angular';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno, oggiIso } from '../../core/formati';
import { AdminInterventiService, InterventiService } from '../../core/interventi.service';
import { AVVISO_OLTRE_10_ORE, ClienteOperatore, Intervento, InterventoInput } from '../../core/modelli';

interface Riga { tipoAttivitaId: number | null; minuti: number; descrizione: string }
/** `auto`: quantità orarie proposte uguali al totale delle attività finché l'utente non la cambia. */
interface Utilizzo { attrezzaturaId: number; quantita: number | null; auto: boolean }

const NESSUNO = 'nessuno';
const PRESSIONE_LUNGA_MS = 500;
const MINUTI_INIZIALI = 60;

const normalizza = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim();

/**
 * Modulo dell'intervento (pagina intera per lo spazio su smartphone): cliente e indirizzo, attività con stepper
 * della durata, attrezzature, mezzo e una sezione "Altro" con note e km manuali. Salva sempre visibile in fondo.
 * Con la rotta `/mese/intervento/:id` (data `admin`) l'Amministratore corregge l'intervento di un dipendente.
 */
@Component({
  selector: 'app-intervento',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonBackButton, IonTitle, IonButton, IonIcon, IonContent, IonList, IonListHeader,
    IonItem, IonLabel, IonNote, IonSearchbar, IonSelect, IonSelectOption, IonSegment, IonSegmentButton, IonInput,
    IonTextarea, IonAccordionGroup, IonAccordion, IonText, IonFooter,
  ],
  styles: `
    .stepper { display: flex; align-items: center; gap: 4px; }
    .stepper strong { min-width: 64px; text-align: center; font-size: 1.1rem; }
    .stepper ion-button { --padding-start: 10px; --padding-end: 10px; touch-action: manipulation; user-select: none; }
    ion-segment { overflow-x: auto; }
    .riga ion-select { flex: 1 1 auto; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button [defaultHref]="admin() ? '/mese' : '/oggi'" text="" /></ion-buttons>
        <ion-title>{{ id() ? (admin() ? 'Correggi intervento' : 'Intervento') : 'Nuovo intervento' }}</ion-title>
        @if (id()) {
          <ion-buttons slot="end">
            <ion-button color="danger" (click)="elimina()" aria-label="Elimina" data-testid="elimina"><ion-icon slot="icon-only" name="trash-outline" /></ion-button>
          </ion-buttons>
        }
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <ion-list lines="full">
        <ion-item>
          <ion-input label="Data" type="date" [max]="oggi" [value]="data()" (ionInput)="data.set($event.detail.value ?? '')" data-testid="campo-data"
            [helperText]="etichettaData()" />
        </ion-item>

        <!-- 1. Cliente e indirizzo -->
        <ion-list-header><ion-label>Cliente</ion-label></ion-list-header>
        @if (cliente(); as c) {
          <ion-item data-testid="cliente-scelto">
            <ion-label><h2>{{ c.nome }}</h2></ion-label>
            <ion-button slot="end" fill="clear" (click)="cambiaCliente()" data-testid="cambia-cliente">Cambia</ion-button>
          </ion-item>
          @if (c.indirizzi.length > 1) {
            <ion-item>
              <ion-select label="Indirizzo" labelPlacement="stacked" interface="action-sheet" [value]="indirizzoId()"
                (ionChange)="indirizzoId.set($event.detail.value)" data-testid="campo-indirizzo">
                @for (i of c.indirizzi; track i.id) {
                  <ion-select-option [value]="i.id">{{ i.etichetta ? i.etichetta + ' · ' : '' }}{{ i.indirizzoCompleto }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
          } @else if (c.indirizzi.length === 1) {
            <ion-item lines="full"><ion-label class="ion-text-wrap"><p data-testid="indirizzo-unico">{{ c.indirizzi[0].indirizzoCompleto }}</p></ion-label></ion-item>
          }
          @if (indirizzo()?.noteAccesso) {
            <ion-item lines="none"><ion-note>{{ indirizzo()!.noteAccesso }}</ion-note></ion-item>
          }
        } @else {
          <ion-searchbar placeholder="Cerca cliente" [value]="cerca()" (ionInput)="cerca.set($event.detail.value ?? '')" data-testid="cerca-cliente" />
          @for (c of clientiTrovati(); track c.id) {
            <ion-item button (click)="scegliCliente(c)" data-testid="opzione-cliente">
              <ion-label>{{ c.nome }}<p>{{ c.indirizzi[0]?.indirizzoCompleto }}</p></ion-label>
            </ion-item>
          } @empty {
            <ion-item lines="none"><ion-note>Nessun cliente trovato</ion-note></ion-item>
          }
        }

        <!-- 2. Attività -->
        <ion-list-header>
          <ion-label>Attività · {{ durata(minutiTotali()) }}</ion-label>
        </ion-list-header>
        @for (r of righe(); track $index; let n = $index) {
          <ion-item class="riga" data-testid="riga-attivita">
            <ion-select aria-label="Attività" placeholder="Scegli l'attività" interface="action-sheet" [value]="r.tipoAttivitaId"
              (ionChange)="aggiornaRiga(n, { tipoAttivitaId: $event.detail.value })" data-testid="campo-attivita">
              @for (a of opzioniAttivita(); track a.id) { <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option> }
            </ion-select>
            @if (righe().length > 1) {
              <ion-button slot="end" fill="clear" color="medium" (click)="rimuoviRiga(n)" aria-label="Togli attività"><ion-icon slot="icon-only" name="close-circle-outline" /></ion-button>
            }
          </ion-item>
          <ion-item lines="full">
            <div class="stepper" slot="start">
              <ion-button fill="outline" aria-label="Meno" data-testid="meno"
                (pointerdown)="premi(n, -1)" (pointerup)="rilascia()" (pointerleave)="rilascia()" (click)="clic(n, -1)"><ion-icon slot="icon-only" name="remove" /></ion-button>
              <strong data-testid="durata">{{ durata(r.minuti) }}</strong>
              <ion-button fill="outline" aria-label="Più" data-testid="piu"
                (pointerdown)="premi(n, 1)" (pointerup)="rilascia()" (pointerleave)="rilascia()" (click)="clic(n, 1)"><ion-icon slot="icon-only" name="add" /></ion-button>
            </div>
            <ion-input aria-label="Dettaglio" placeholder="Dettaglio (facoltativo)" [value]="r.descrizione" maxlength="200"
              (ionInput)="aggiornaRiga(n, { descrizione: $event.detail.value ?? '' })" />
          </ion-item>
        }
        <ion-item lines="none">
          <ion-button fill="clear" (click)="aggiungiRiga()" data-testid="aggiungi-attivita"><ion-icon slot="start" name="add" />Aggiungi attività</ion-button>
        </ion-item>
        <ion-item lines="none"><ion-note>Tieni premuto − o + per una variazione di un'ora</ion-note></ion-item>

        <!-- 3. Attrezzature e materiali -->
        <ion-list-header><ion-label>Attrezzature e materiali</ion-label></ion-list-header>
        @for (u of utilizzi(); track u.attrezzaturaId; let n = $index) {
          <ion-item data-testid="riga-attrezzatura">
            <ion-input [label]="nomeAttrezzatura(u.attrezzaturaId) + ' (' + unita(u.attrezzaturaId) + ')'" labelPlacement="stacked"
              type="number" inputmode="decimal" min="0" step="0.5" [value]="quantita(u)" data-testid="campo-quantita"
              (ionInput)="aggiornaQuantita(n, $event.detail.value)" />
            <ion-button slot="end" fill="clear" color="medium" (click)="rimuoviUtilizzo(n)" aria-label="Togli"><ion-icon slot="icon-only" name="close-circle-outline" /></ion-button>
          </ion-item>
        }
        @if (attrezzatureDisponibili().length) {
          <ion-item>
            <ion-select label="Aggiungi" placeholder="Attrezzatura o materiale" interface="action-sheet" [value]="null"
              (ionChange)="aggiungiUtilizzo($event)" data-testid="aggiungi-attrezzatura">
              @for (a of attrezzatureDisponibili(); track a.id) { <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option> }
            </ion-select>
          </ion-item>
        }

        <!-- 4. Mezzo -->
        <ion-list-header><ion-label>Mezzo</ion-label></ion-list-header>
        <ion-item lines="full">
          <ion-segment [value]="mezzo()" (ionChange)="mezzo.set($any($event.detail.value))" scrollable data-testid="campo-mezzo">
            @for (m of opzioniMezzi(); track m.id) {
              <ion-segment-button [value]="'m' + m.id" [attr.data-testid]="'mezzo-' + m.id"><ion-label>{{ m.nome }}</ion-label></ion-segment-button>
            }
            <ion-segment-button value="nessuno" data-testid="mezzo-nessuno"><ion-label>Nessuno (con un collega)</ion-label></ion-segment-button>
          </ion-segment>
        </ion-item>
      </ion-list>

      <!-- 5. Altro -->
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

      @if (errore()) {
        <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text>
      }
    </ion-content>

    <ion-footer>
      <ion-toolbar>
        <ion-button expand="block" class="ion-padding-horizontal" (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva">Salva</ion-button>
      </ion-toolbar>
    </ion-footer>`,
})
export class InterventoPage implements ViewWillEnter {
  private readonly api = inject(InterventiService);
  private readonly adminApi = inject(AdminInterventiService);
  private readonly cataloghiSrv = inject(CataloghiService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly route = inject(ActivatedRoute);
  private readonly nav = inject(NavController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly oggi = oggiIso();
  readonly durata = durata;
  readonly id = signal<number | null>(null);
  /** Modifica dall'area amministrativa: API con gli interventi di tutti, ritorno all'elenco del mese. */
  readonly admin = signal(false);
  readonly data = signal(oggiIso());
  readonly clienteId = signal<number | null>(null);
  readonly indirizzoId = signal<number | null>(null);
  readonly cerca = signal('');
  readonly righe = signal<Riga[]>([]);
  readonly utilizzi = signal<Utilizzo[]>([]);
  /** `m<id>` oppure `nessuno`; vuoto finché non si sceglie. */
  readonly mezzo = signal('');
  readonly note = signal('');
  readonly kmManuali = signal<string | number>('');
  altroAperto = false;
  readonly errore = signal('');
  readonly inCorso = signal(false);
  /** Intervento in modifica: le sue anagrafiche restano selezionabili anche se nel frattempo disattivate. */
  private readonly originale = signal<Intervento | null>(null);

  readonly cataloghi = this.cataloghiSrv.cataloghi;
  readonly passo = computed(() => this.cataloghi()?.passoMinuti ?? 15);
  readonly etichettaData = computed(() => (this.data() ? etichettaGiorno(this.data()) : ''));

  readonly clienti = computed<ClienteOperatore[]>(() => {
    const elenco = this.clientiSrv.clienti() ?? [];
    const o = this.originale();
    if (!o || elenco.some((c) => c.id === o.clienteId)) return elenco;
    return [...elenco, {
      id: o.clienteId, nome: o.clienteNome,
      indirizzi: [{ id: o.indirizzoClienteId, etichetta: o.indirizzoEtichetta, indirizzoCompleto: o.indirizzo, latitudine: null, longitudine: null, noteAccesso: null, predefinito: true }],
    }];
  });
  readonly cliente = computed(() => this.clienti().find((c) => c.id === this.clienteId()) ?? null);
  readonly indirizzo = computed(() => this.cliente()?.indirizzi.find((i) => i.id === this.indirizzoId()) ?? null);
  readonly clientiTrovati = computed(() => {
    const q = normalizza(this.cerca());
    return this.clienti().filter((c) => !q || normalizza(c.nome).includes(q)).slice(0, 30);
  });

  readonly opzioniAttivita = computed(() => {
    const elenco = [...(this.cataloghi()?.attivita ?? [])];
    for (const r of this.originale()?.attivita ?? [])
      if (!elenco.some((a) => a.id === r.tipoAttivitaId)) elenco.push({ id: r.tipoAttivitaId, nome: r.nome });
    return elenco;
  });
  private readonly opzioniAttrezzature = computed(() => {
    const elenco = [...(this.cataloghi()?.attrezzature ?? [])];
    for (const u of this.originale()?.attrezzature ?? [])
      if (!elenco.some((a) => a.id === u.attrezzaturaId))
        elenco.push({ id: u.attrezzaturaId, nome: u.nome, unitaMisura: u.unitaMisura, tipoCosto: u.unitaMisura === 'h' ? 'Orario' : 'Unitario' });
    return elenco;
  });
  readonly attrezzatureDisponibili = computed(() =>
    this.opzioniAttrezzature().filter((a) => !this.utilizzi().some((u) => u.attrezzaturaId === a.id)));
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

  private timer?: ReturnType<typeof setTimeout>;
  private pressioneLunga = false;

  constructor() {
    addIcons({ add, remove, closeCircleOutline, trashOutline });
  }

  async ionViewWillEnter() {
    this.reimposta();
    this.admin.set(this.route.snapshot.data['admin'] === true);
    const param = this.route.snapshot.paramMap.get('id');
    const id = param && param !== 'nuovo' ? Number(param) : null;
    this.id.set(id);
    const data = this.route.snapshot.queryParamMap.get('data');
    if (!id && data && data <= this.oggi) this.data.set(data);

    try {
      await Promise.all([this.cataloghiSrv.carica(), this.clientiSrv.carica()]);
      if (id) this.applica(this.admin() ? await this.adminApi.leggi(id) : await this.api.leggi(id));
      else this.proponi();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private reimposta() {
    this.originale.set(null);
    this.data.set(this.oggi);
    this.clienteId.set(null);
    this.indirizzoId.set(null);
    this.cerca.set('');
    this.righe.set([]);
    this.utilizzi.set([]);
    this.mezzo.set('');
    this.note.set('');
    this.kmManuali.set('');
    this.altroAperto = false;
    this.errore.set('');
  }

  /** Nuovo intervento: una riga di attività e l'ultimo mezzo usato. */
  private proponi() {
    this.righe.set([{ tipoAttivitaId: this.cataloghi()?.attivita[0]?.id ?? null, minuti: Math.max(MINUTI_INIZIALI, this.passo()), descrizione: '' }]);
    const mezzi = this.cataloghi()?.mezzi ?? [];
    const ultimo = this.api.ultimoMezzo();
    if (ultimo === null || mezzi.length === 0) this.mezzo.set(NESSUNO);
    else if (ultimo !== undefined && mezzi.some((m) => m.id === ultimo)) this.mezzo.set('m' + ultimo);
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
    this.altroAperto = !!i.note || i.kmManuali !== null;
  }

  // --- Cliente e indirizzo ---

  scegliCliente(c: ClienteOperatore) {
    this.clienteId.set(c.id);
    const predefinito = c.indirizzi.find((i) => i.predefinito) ?? (c.indirizzi.length === 1 ? c.indirizzi[0] : null);
    this.indirizzoId.set(predefinito?.id ?? null);
  }

  cambiaCliente() {
    this.clienteId.set(null);
    this.indirizzoId.set(null);
    this.cerca.set('');
  }

  // --- Attività ---

  aggiornaRiga(n: number, modifica: Partial<Riga>) {
    this.righe.update((r) => r.map((x, i) => (i === n ? { ...x, ...modifica } : x)));
  }

  aggiungiRiga() {
    this.righe.update((r) => [...r, { tipoAttivitaId: null, minuti: Math.max(MINUTI_INIZIALI, this.passo()), descrizione: '' }]);
  }

  rimuoviRiga(n: number) { this.righe.update((r) => r.filter((_, i) => i !== n)); }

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

  aggiungiUtilizzo(ev: CustomEvent<{ value: number | null }>) {
    const id = ev.detail.value;
    if (id === null) return;
    const orario = this.attrezzatura(id)?.tipoCosto === 'Orario';
    this.utilizzi.update((u) => [...u, { attrezzaturaId: id, quantita: orario ? null : 1, auto: orario }]);
    // Il select torna vuoto, pronto per la prossima aggiunta.
    (ev.target as HTMLIonSelectElement).value = null;
  }

  aggiornaQuantita(n: number, v: string | number | null | undefined) {
    const q = v === '' || v === null || v === undefined ? null : Number(String(v).replace(',', '.'));
    this.utilizzi.update((u) => u.map((x, i) => (i === n ? { ...x, quantita: Number.isNaN(q) ? null : q, auto: false } : x)));
  }

  rimuoviUtilizzo(n: number) { this.utilizzi.update((u) => u.filter((_, i) => i !== n)); }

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
      attivita: this.righe().map((r) => ({ tipoAttivitaId: r.tipoAttivitaId!, minuti: r.minuti, descrizione: r.descrizione.trim() || null })),
      attrezzature: this.utilizzi().map((u) => ({ attrezzaturaId: u.attrezzaturaId, quantita: this.quantita(u)! })),
    };
  }

  async salva() {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const id = this.id();
      const salvato = id && this.admin() ? await this.adminApi.modifica(id, this.richiesta())
        : id ? await this.api.modifica(id, this.richiesta()) : await this.api.crea(this.richiesta());
      if (salvato.avvisi.includes(AVVISO_OLTRE_10_ORE)) await this.avvisa('Più di 10 ore oggi: controlla', 'warning');
      await this.indietro(salvato.data);
    } catch (e) {
      await this.gestisciErrore(e);
    } finally {
      this.inCorso.set(false);
    }
  }

  async elimina() {
    const id = this.id();
    if (!id) return;
    const conferma = await this.alert.create({
      header: 'Eliminare l\'intervento?',
      message: `${this.cliente()?.nome ?? ''} · ${durata(this.minutiTotali())}`,
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Elimina', role: 'destructive' }],
    });
    await conferma.present();
    if ((await conferma.onDidDismiss()).role !== 'destructive') return;
    try {
      await (this.admin() ? this.adminApi.elimina(id) : this.api.elimina(id));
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
      : this.nav.navigateBack(['/oggi'], { queryParams: { data } });
  }

  /** 409 = mese chiuso: lo si dice chiaramente, il modulo non si può salvare. */
  private async gestisciErrore(e: unknown) {
    const msg = messaggioErroreApi(e);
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

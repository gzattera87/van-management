import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { addIcons } from 'ionicons';
import { add, closeCircleOutline, copyOutline, remove, trashOutline } from 'ionicons/icons';
import {
  AlertController, IonButton, IonButtons, IonChip, IonContent, IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList,
  IonListHeader, IonNote, IonSearchbar, IonSelect, IonSelectOption, IonText, IonTextarea, IonTitle, IonToolbar, ModalController,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, spostaGiorni } from '../../core/formati';
import { ClienteOperatore, LavoroDaFare, LavoroPianificato, LavoroPianificatoInput } from '../../core/modelli';
import { PersonaGriglia, PianificazioneService } from '../../core/pianificazione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { LookupNuovoDirective, NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';
import { DURATE_RAPIDE } from '../intervento/intervento.page';

/** `minuti` 0 = durata non indicata. */
interface Riga { tipoAttivitaId: number | null; minuti: number; descrizione: string }

const normalizza = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim();

/**
 * Nuovo lavoro pianificato o modifica: data e ora (vuota = giornata intera), cliente e indirizzo, dipendenti, attività
 * previste con durata facoltativa e note. In modifica anche Duplica, Annulla lavoro ed Elimina; un lavoro annullato è
 * in sola lettura. Si chiude con ruolo `salvato` quando qualcosa è cambiato sul server.
 */
@Component({
  selector: 'app-modale-lavoro',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonTitle, IonContent, IonList, IonListHeader, IonItem, IonLabel, IonNote,
    IonInput, IonSearchbar, IonSelect, IonSelectOption, IonChip, IonTextarea, IonText, IonIcon, LookupNuovoDirective,
  ],
  styles: `
    .chips { display: flex; flex-wrap: wrap; padding: 4px 12px; }
    .chips ion-chip { margin: 2px 4px 2px 0; }
    .stepper { display: flex; align-items: center; gap: 4px; }
    .stepper strong { min-width: 64px; text-align: center; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="chiudi()" data-testid="chiudi-lavoro">Chiudi</ion-button></ion-buttons>
        <ion-title>{{ titolo() }}</ion-title>
        @if (!annullato()) {
          <ion-buttons slot="end">
            <ion-button strong (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva-lavoro">Salva</ion-button>
          </ion-buttons>
        }
      </ion-toolbar>
    </ion-header>

    <ion-content>
      @if (annullato()) {
        <ion-text color="medium"><p class="ion-padding-horizontal" data-testid="lavoro-annullato">Lavoro annullato: non si può modificare</p></ion-text>
      }
      <ion-list lines="full" [attr.inert]="annullato() ? '' : null">
        <ion-item>
          <ion-input label="Data" type="date" [value]="data()" (ionInput)="data.set($event.detail.value ?? '')" data-testid="lavoro-data" />
        </ion-item>
        <ion-item>
          <ion-input label="Ora di inizio" type="time" [value]="ora()" (ionInput)="ora.set($event.detail.value ?? '')" data-testid="lavoro-ora"
            helperText="Vuota = giornata intera" />
        </ion-item>

        <ion-list-header><ion-label>Cliente</ion-label></ion-list-header>
        @if (cliente(); as c) {
          <ion-item>
            <ion-label data-testid="lavoro-cliente"><h2>{{ c.nome }}</h2></ion-label>
            <ion-button slot="end" fill="clear" (click)="cambiaCliente()">Cambia</ion-button>
          </ion-item>
          @if (c.indirizzi.length > 1 || azienda.amministratore()) {
            <ion-item>
              <ion-select label="Indirizzo" labelPlacement="stacked" interface="action-sheet" [value]="indirizzoId()"
                appLookupNuovo="indirizzo" [lookupProprieta]="{ clienteId: c.id }" (scelto)="indirizzoId.set($any($event))" data-testid="lavoro-indirizzo">
                @for (i of c.indirizzi; track i.id) {
                  <ion-select-option [value]="i.id">{{ i.etichetta ? i.etichetta + ' · ' : '' }}{{ i.indirizzoCompleto }}</ion-select-option>
                }
                @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
              </ion-select>
            </ion-item>
          } @else {
            <ion-item><ion-label class="ion-text-wrap"><p>{{ c.indirizzi[0]?.indirizzoCompleto }}</p></ion-label></ion-item>
          }
        } @else {
          <ion-searchbar placeholder="Cerca cliente" [value]="cerca()" (ionInput)="cerca.set($event.detail.value ?? '')" data-testid="lavoro-cerca-cliente" />
          @for (c of clientiTrovati(); track c.id) {
            <ion-item button (click)="scegliCliente(c)" data-testid="lavoro-opzione-cliente">
              <ion-label>{{ c.nome }}<p>{{ c.indirizzi[0]?.indirizzoCompleto }}</p></ion-label>
            </ion-item>
          } @empty {
            <ion-item lines="none"><ion-note>Nessun cliente trovato</ion-note></ion-item>
          }
          @if (azienda.amministratore()) {
            <ion-item button (click)="nuovoCliente()" data-testid="lavoro-nuovo-cliente">
              <ion-icon slot="start" name="add" color="primary" />
              <ion-label color="primary">Nuovo cliente</ion-label>
            </ion-item>
          }
        }

        @if (cliente() && opzioniVoci().length) {
          <ion-item>
            <ion-select label="Dalla lista lavori" labelPlacement="stacked" interface="action-sheet" [value]="voceId()"
              (ionChange)="scegliVoce($event.detail.value)" data-testid="lavoro-voce">
              <ion-select-option [value]="null">Nessuna</ion-select-option>
              @for (v of opzioniVoci(); track v.id) { <ion-select-option [value]="v.id">{{ v.testo }}</ion-select-option> }
            </ion-select>
          </ion-item>
        }

        <ion-list-header><ion-label>Chi ci va</ion-label></ion-list-header>
        <div class="chips">
          @for (p of persone(); track p.dipendenteId) {
            <ion-chip [outline]="!dipendentiIds().includes(p.dipendenteId)" [color]="dipendentiIds().includes(p.dipendenteId) ? 'primary' : ''"
              (click)="cambiaDipendente(p.dipendenteId)" [attr.data-testid]="'assegna-' + p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-chip>
          }
        </div>

        <ion-list-header><ion-label>Attività previste</ion-label></ion-list-header>
        <div class="chips">
          @for (a of opzioniAttivita(); track a.id) {
            <ion-chip outline (click)="aggiungiAttivita(a.id)" [attr.data-testid]="'lavoro-attivita-' + a.id">{{ a.nome }}</ion-chip>
          }
          @if (azienda.amministratore()) {
            <ion-chip outline (click)="nuovaAttivita()" data-testid="lavoro-nuova-attivita"><ion-icon name="add" /><ion-label>Nuova</ion-label></ion-chip>
          }
        </div>
        @for (r of righe(); track $index; let n = $index) {
          <ion-item data-testid="lavoro-riga">
            <ion-label class="ion-text-wrap">{{ nomeAttivita(r.tipoAttivitaId) }}</ion-label>
            <div class="stepper" slot="end">
              <ion-button fill="outline" aria-label="Meno" (click)="varia(n, -1)"><ion-icon slot="icon-only" name="remove" /></ion-button>
              <strong>{{ r.minuti ? durata(r.minuti) : '—' }}</strong>
              <ion-button fill="outline" aria-label="Più" (click)="varia(n, 1)"><ion-icon slot="icon-only" name="add" /></ion-button>
              <ion-button fill="clear" color="medium" aria-label="Togli attività" (click)="rimuoviRiga(n)"><ion-icon slot="icon-only" name="close-circle-outline" /></ion-button>
            </div>
          </ion-item>
          <div class="chips">
            @for (m of durateRapide; track m) {
              <ion-chip [outline]="r.minuti !== m" [color]="r.minuti === m ? 'primary' : ''" (click)="impostaMinuti(n, r.minuti === m ? 0 : m)"
                [attr.data-testid]="'lavoro-durata-' + m">{{ durata(m) }}</ion-chip>
            }
          </div>
        }

        <ion-item>
          <ion-textarea label="Note" labelPlacement="floating" [autoGrow]="true" maxlength="1000" [value]="note()"
            (ionInput)="note.set($event.detail.value ?? '')" data-testid="lavoro-note" />
        </ion-item>
      </ion-list>

      @if (errore()) {
        <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text>
      }

      @if (lavoro) {
        <div class="ion-padding">
          <ion-button expand="block" fill="outline" (click)="duplica()" [disabled]="inCorso() || modificato()" data-testid="duplica-lavoro">
            <ion-icon slot="start" name="copy-outline" />Duplica
          </ion-button>
          @if (modificato()) {
            <p class="ion-text-center"><ion-note>Salva le modifiche prima di duplicare</ion-note></p>
          }
          @if (!annullato()) {
            <ion-button expand="block" fill="outline" color="warning" (click)="annullaLavoro()" [disabled]="inCorso()" data-testid="annulla-lavoro">
              Annulla lavoro
            </ion-button>
          }
          <ion-button expand="block" fill="clear" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina-lavoro">
            <ion-icon slot="start" name="trash-outline" />Elimina
          </ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleLavoro implements OnInit {
  private readonly modal = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly api = inject(PianificazioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly cataloghiSrv = inject(CataloghiService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly creazione = inject(CreazioneInLineaService);
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;

  /** Impostati da ModalController (componentProps): il lavoro da modificare, oppure la data (e il dipendente) di partenza. */
  lavoro?: LavoroPianificato;
  dataIniziale = '';
  dipendenteIniziale: number | null = null;

  readonly durata = durata;
  readonly durateRapide = DURATE_RAPIDE;
  readonly data = signal('');
  readonly ora = signal('');
  readonly clienteId = signal<number | null>(null);
  readonly indirizzoId = signal<number | null>(null);
  readonly cerca = signal('');
  readonly dipendentiIds = signal<number[]>([]);
  readonly righe = signal<Riga[]>([]);
  readonly note = signal('');
  /** Voce della lista lavori collegata, facoltativa. */
  readonly voceId = signal<number | null>(null);
  /** Voci aperte del cliente scelto. */
  private readonly voci = signal<LavoroDaFare[]>([]);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  private readonly dipendenti = signal<PersonaGriglia[]>([]);
  private readonly originale = signal<LavoroPianificato | null>(null);

  /** Il modulo com'era all'apertura: "Duplica" copia il lavoro salvato, non le modifiche in corso. */
  private readonly iniziale = signal('');
  readonly modificato = computed(() => !!this.originale() && JSON.stringify(this.richiesta()) !== this.iniziale());
  readonly annullato = computed(() => this.originale()?.stato === 'Annullato');
  readonly titolo = computed(() => (this.originale() ? 'Lavoro' : 'Nuovo lavoro'));
  private readonly passo = computed(() => this.cataloghiSrv.cataloghi()?.passoMinuti ?? 15);

  /** I clienti attivi, più quello del lavoro anche se nel frattempo disattivato. */
  readonly clienti = computed<ClienteOperatore[]>(() => {
    const elenco = this.clientiSrv.clienti() ?? [];
    const l = this.originale();
    if (!l) return elenco;
    const attuale = elenco.find((c) => c.id === l.clienteId);
    if (attuale?.indirizzi.some((i) => i.id === l.indirizzoClienteId)) return elenco;
    // Anche l'indirizzo del lavoro resta visibile e selezionabile se nel frattempo disattivato.
    const indirizzo = {
      id: l.indirizzoClienteId, etichetta: [l.indirizzoEtichetta, 'non più attivo'].filter(Boolean).join(' · '),
      indirizzoCompleto: l.indirizzo, latitudine: null, longitudine: null, noteAccesso: null, predefinito: false,
    };
    return attuale
      ? elenco.map((c) => (c === attuale ? { ...c, indirizzi: [...c.indirizzi, indirizzo] } : c))
      : [...elenco, { id: l.clienteId, nome: l.clienteNome, indirizzi: [indirizzo] }];
  });
  readonly cliente = computed(() => this.clienti().find((c) => c.id === this.clienteId()) ?? null);
  readonly clientiTrovati = computed(() => {
    const q = normalizza(this.cerca());
    return this.clienti().filter((c) => !q || normalizza(c.nome).includes(q)).slice(0, 30);
  });
  /** Chi registra ore ed è attivo, più chi è già assegnato. */
  readonly persone = computed(() => {
    const elenco = [...this.dipendenti()];
    for (const a of this.originale()?.dipendenti ?? []) if (!elenco.some((p) => p.dipendenteId === a.dipendenteId)) elenco.push(a);
    return elenco;
  });
  readonly opzioniAttivita = computed(() => {
    const elenco = [...(this.cataloghiSrv.cataloghi()?.attivita ?? [])];
    for (const r of this.originale()?.attivita ?? [])
      if (!elenco.some((a) => a.id === r.tipoAttivitaId)) elenco.push({ id: r.tipoAttivitaId, nome: r.nome });
    return elenco;
  });

  /** Le voci aperte del cliente, più quella già collegata anche se nel frattempo chiusa. */
  readonly opzioniVoci = computed(() => {
    const elenco = this.voci().map((v) => ({ id: v.id, testo: v.minutiResidui ? `${v.descrizione} · restano ${durata(v.minutiResidui)}` : v.descrizione }));
    const l = this.originale();
    if (l?.lavoroDaFareId && l.clienteId === this.clienteId() && !elenco.some((v) => v.id === l.lavoroDaFareId))
      elenco.push({ id: l.lavoroDaFareId, testo: l.lavoroDaFareDescrizione ?? 'Lavoro in lista' });
    return elenco;
  });

  readonly valido = computed(() =>
    !!this.data() && this.clienteId() !== null && this.indirizzoId() !== null && this.dipendentiIds().length > 0
    && this.righe().every((r) => r.tipoAttivitaId !== null));

  constructor() {
    addIcons({ add, remove, closeCircleOutline, copyOutline, trashOutline });
  }

  async ngOnInit() {
    const l = this.lavoro;
    if (l) {
      this.originale.set(l);
      this.data.set(l.data);
      this.ora.set(l.oraInizio?.slice(0, 5) ?? '');
      this.clienteId.set(l.clienteId);
      this.indirizzoId.set(l.indirizzoClienteId);
      this.dipendentiIds.set(l.dipendenti.map((d) => d.dipendenteId));
      this.righe.set(l.attivita.map((a) => ({ tipoAttivitaId: a.tipoAttivitaId, minuti: a.minuti ?? 0, descrizione: a.descrizione ?? '' })));
      this.note.set(l.note ?? '');
      this.voceId.set(l.lavoroDaFareId ?? null);
      this.iniziale.set(JSON.stringify(this.richiesta()));
    } else {
      this.data.set(this.dataIniziale);
      if (this.dipendenteIniziale !== null) this.dipendentiIds.set([this.dipendenteIniziale]);
    }
    try {
      const [dipendenti] = await Promise.all([this.anagrafiche.dipendenti(), this.cataloghiSrv.carica(), this.clientiSrv.carica()]);
      this.dipendenti.set(dipendenti.filter((d) => d.attivo && d.registraOre)
        .map((d) => ({ dipendenteId: d.id, nome: d.nome, cognome: d.cognome })));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
    if (l) await this.caricaVoci(l.clienteId);
  }

  scegliCliente(c: ClienteOperatore) {
    this.clienteId.set(c.id);
    const predefinito = c.indirizzi.find((i) => i.predefinito) ?? (c.indirizzi.length === 1 ? c.indirizzi[0] : null);
    this.indirizzoId.set(predefinito?.id ?? null);
    return this.caricaVoci(c.id);
  }

  async nuovoCliente(): Promise<void> {
    const c = await this.creazione.crea('cliente', { nomeIniziale: this.cerca().trim() });
    if (c) await this.scegliCliente(c);
  }

  async nuovaAttivita(): Promise<void> {
    const a = await this.creazione.crea('attivita');
    if (a) this.aggiungiAttivita(a.id);
  }

  cambiaCliente() {
    this.clienteId.set(null);
    this.indirizzoId.set(null);
    this.voceId.set(null);
    this.voci.set([]);
    this.cerca.set('');
  }

  /** Il collegamento è facoltativo: se l'elenco non si carica, il lavoro si pianifica lo stesso. */
  private async caricaVoci(clienteId: number) {
    try {
      const voci = await this.api.voci({ clienteId });
      if (this.clienteId() === clienteId) this.voci.set(voci);
    } catch {
      this.voci.set([]);
    }
  }

  /** Collega la voce e, se attività o note sono vuote, le riprende dalla voce. */
  scegliVoce(id: number | null) {
    this.voceId.set(id);
    const v = this.voci().find((x) => x.id === id);
    if (!v) return;
    if (!this.righe().length) this.righe.set([{ tipoAttivitaId: v.tipoAttivitaId, minuti: 0, descrizione: v.descrizione }]);
    if (!this.note().trim()) this.note.set(v.note ?? '');
  }

  cambiaDipendente(id: number) {
    this.dipendentiIds.update((d) => (d.includes(id) ? d.filter((x) => x !== id) : [...d, id]));
  }

  nomeAttivita(id: number | null) { return this.opzioniAttivita().find((a) => a.id === id)?.nome ?? 'Attività'; }
  aggiungiAttivita(tipoAttivitaId: number) { this.righe.update((r) => [...r, { tipoAttivitaId, minuti: 0, descrizione: '' }]); }
  rimuoviRiga(n: number) { this.righe.update((r) => r.filter((_, i) => i !== n)); }
  impostaMinuti(n: number, minuti: number) { this.righe.update((r) => r.map((x, i) => (i === n ? { ...x, minuti } : x))); }
  /** Un passo in più o in meno; sotto il primo passo la durata torna non indicata. */
  varia(n: number, verso: 1 | -1) { this.impostaMinuti(n, Math.max(0, this.righe()[n].minuti + verso * this.passo())); }

  richiesta(): LavoroPianificatoInput {
    return {
      data: this.data(),
      oraInizio: this.ora() ? `${this.ora().slice(0, 5)}:00` : null,
      clienteId: this.clienteId()!,
      indirizzoClienteId: this.indirizzoId()!,
      dipendentiIds: this.dipendentiIds(),
      attivita: this.righe().map((r) => ({ tipoAttivitaId: r.tipoAttivitaId!, minuti: r.minuti || null, descrizione: r.descrizione.trim() || null })),
      note: this.note().trim() || null,
      lavoroDaFareId: this.voceId(),
    };
  }

  chiudi() { return this.modal.dismiss(undefined, 'annulla'); }

  salva() {
    const l = this.originale();
    return this.esegui(() => (l ? this.api.modifica(l.id, this.richiesta()) : this.api.crea(this.richiesta())), 'Lavoro salvato');
  }

  async duplica() {
    const l = this.originale()!;
    const a = await this.alert.create({
      header: 'Duplica il lavoro',
      message: 'Stessi dati e dipendenti, in un\'altra data.',
      inputs: [{ name: 'data', type: 'date', value: spostaGiorni(l.data, 7), attributes: { 'data-testid': 'data-duplica' } }],
      buttons: [{ text: 'Indietro', role: 'cancel' }, { text: 'Duplica', role: 'confirm' }],
    });
    await a.present();
    const r = await a.onDidDismiss<{ values: { data: string } }>();
    const data = r.data?.values?.data;
    if (r.role === 'confirm' && data) await this.esegui(() => this.api.duplica(l.id, data), 'Lavoro duplicato');
  }

  async annullaLavoro() {
    const l = this.originale()!;
    if (await this.conferma('Annullare il lavoro?', 'Sparisce dalle agende e dai calendari dei dipendenti.', 'Annulla lavoro'))
      await this.esegui(() => this.api.annulla(l.id), 'Lavoro annullato');
  }

  async elimina() {
    const l = this.originale()!;
    if (await this.conferma('Eliminare il lavoro?', `${l.clienteNome}: non resterà traccia nella pianificazione.`, 'Elimina'))
      await this.esegui(() => this.api.elimina(l.id), 'Lavoro eliminato');
  }

  private async conferma(header: string, message: string, azione: string) {
    const a = await this.alert.create({
      header, message,
      buttons: [{ text: 'Indietro', role: 'cancel' }, { text: azione, role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-azione' } }],
    });
    await a.present();
    return (await a.onDidDismiss()).role === 'destructive';
  }

  private async esegui(azione: () => Promise<unknown>, messaggio: string) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
      await this.modal.dismiss(messaggio, 'salvato');
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

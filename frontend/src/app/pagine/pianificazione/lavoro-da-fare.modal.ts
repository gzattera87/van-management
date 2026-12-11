import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { addIcons } from 'ionicons';
import { add, trashOutline } from 'ionicons/icons';
import {
  AlertController, IonButton, IonButtons, IonContent, IonHeader, IonIcon, IonInput, IonItem, IonLabel, IonList, IonNote,
  IonSearchbar, IonSelect, IonSelectOption, IonText, IonTextarea, IonTitle, IonToolbar, ModalController,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { numeroIt } from '../../core/formati';
import { ClienteOperatore, LavoroDaFare, LavoroDaFareInput } from '../../core/modelli';
import { PersonaGriglia, PianificazioneService } from '../../core/pianificazione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { LookupNuovoDirective, NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';

const normalizza = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim();

/**
 * Nuova voce della lista lavori o modifica, con Chiudi, Riapri ed Elimina. La stima si scrive in ore-persona e si invia in
 * minuti. Si chiude con ruolo `salvato` quando qualcosa è cambiato sul server.
 */
@Component({
  selector: 'app-modale-lavoro-da-fare',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonTitle, IonContent, IonList, IonItem, IonLabel, IonNote, IonInput,
    IonSearchbar, IonSelect, IonSelectOption, IonTextarea, IonText, IonIcon, LookupNuovoDirective,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="indietro()" data-testid="indietro-voce">Indietro</ion-button></ion-buttons>
        <ion-title>{{ voce ? 'Lavoro in lista' : 'Nuovo lavoro in lista' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva-voce">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <ion-list lines="full">
        <ion-item>
          <ion-input label="Cosa fare" labelPlacement="floating" maxlength="200" [value]="descrizione()"
            (ionInput)="descrizione.set($event.detail.value ?? '')" data-testid="voce-descrizione" />
        </ion-item>
        <ion-item>
          <ion-select label="Attività" interface="action-sheet" [value]="tipoAttivitaId()"
            appLookupNuovo="attivita" (scelto)="tipoAttivitaId.set($any($event))" data-testid="voce-attivita">
            @for (a of opzioniAttivita(); track a.id) { <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option> }
            @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
          </ion-select>
        </ion-item>

        @if (cliente(); as c) {
          <ion-item>
            <ion-label data-testid="voce-cliente"><p>Cliente</p><h2>{{ c.nome }}</h2></ion-label>
            <ion-button slot="end" fill="clear" (click)="cambiaCliente()">Cambia</ion-button>
          </ion-item>
          <ion-item>
            <ion-select label="Indirizzo" labelPlacement="stacked" interface="action-sheet" [value]="indirizzoId()"
              appLookupNuovo="indirizzo" [lookupProprieta]="{ clienteId: c.id }" (scelto)="indirizzoId.set($any($event))" data-testid="voce-indirizzo">
              @for (i of c.indirizzi; track i.id) {
                <ion-select-option [value]="i.id">{{ i.etichetta ? i.etichetta + ' · ' : '' }}{{ i.indirizzoCompleto }}</ion-select-option>
              }
              @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
            </ion-select>
          </ion-item>
        } @else {
          <ion-searchbar placeholder="Cerca cliente" [value]="cerca()" (ionInput)="cerca.set($event.detail.value ?? '')" data-testid="voce-cerca-cliente" />
          @for (c of clientiTrovati(); track c.id) {
            <ion-item button (click)="scegliCliente(c)" data-testid="voce-opzione-cliente">
              <ion-label>{{ c.nome }}<p>{{ c.indirizzi[0]?.indirizzoCompleto }}</p></ion-label>
            </ion-item>
          } @empty {
            <ion-item lines="none"><ion-note>Nessun cliente trovato</ion-note></ion-item>
          }
          @if (azienda.amministratore()) {
            <ion-item button (click)="nuovoCliente()" data-testid="voce-nuovo-cliente">
              <ion-icon slot="start" name="add" color="primary" />
              <ion-label color="primary">Nuovo cliente</ion-label>
            </ion-item>
          }
        }

        <ion-item>
          <ion-input label="Stima (ore-persona)" type="number" inputmode="decimal" min="0" [step]="passoOre()" [value]="ore()"
            (ionInput)="ore.set($event.detail.value ?? '')" data-testid="voce-ore" />
        </ion-item>
        @if (erroreOre()) { <ion-item lines="none"><ion-note color="danger" data-testid="errore-ore">{{ erroreOre() }}</ion-note></ion-item> }
        <ion-item>
          <ion-select label="Preferito" interface="action-sheet" [value]="preferitoId()"
            (ionChange)="preferitoId.set($event.detail.value)" data-testid="voce-preferito">
            <ion-select-option [value]="null">Nessuno</ion-select-option>
            @for (p of persone(); track p.dipendenteId) { <ion-select-option [value]="p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-input label="Non prima del" type="date" [value]="nonPrimaDel()" (ionInput)="nonPrimaDel.set($event.detail.value ?? '')" data-testid="voce-non-prima" />
        </ion-item>
        <ion-item>
          <ion-input label="Entro il" type="date" [value]="entroIl()" (ionInput)="entroIl.set($event.detail.value ?? '')" data-testid="voce-entro" />
        </ion-item>
        @if (dateInvertite()) {
          <ion-item lines="none"><ion-note color="danger" data-testid="errore-date">"Entro il" precede "Non prima del"</ion-note></ion-item>
        }
        <ion-item>
          <ion-textarea label="Note" labelPlacement="floating" [autoGrow]="true" maxlength="1000" [value]="note()"
            (ionInput)="note.set($event.detail.value ?? '')" data-testid="voce-note" />
        </ion-item>
      </ion-list>

      @if (errore()) {
        <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text>
      }

      @if (voce) {
        <div class="ion-padding">
          @if (voce.stato === 'Chiuso') {
            <ion-button expand="block" fill="outline" (click)="riapri()" [disabled]="inCorso()" data-testid="riapri-voce">Riapri</ion-button>
            @if (voce.chiusuraAutomatica) {
              <ion-note class="ion-text-wrap" data-testid="riapri-nota">
                Chiusa per le ore registrate. Resterà aperta finché non la chiudi tu.
              </ion-note>
            }
          } @else {
            <ion-button expand="block" fill="outline" color="warning" (click)="chiudiVoce()" [disabled]="inCorso()" data-testid="chiudi-voce">
              Chiudi il lavoro
            </ion-button>
          }
          <ion-button expand="block" fill="clear" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina-voce">
            <ion-icon slot="start" name="trash-outline" />Elimina
          </ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleLavoroDaFare implements OnInit {
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly api = inject(PianificazioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly cataloghiSrv = inject(CataloghiService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly creazione = inject(CreazioneInLineaService);
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;

  /** Impostata da ModalController (componentProps) in modifica. */
  voce?: LavoroDaFare;

  readonly descrizione = signal('');
  readonly tipoAttivitaId = signal<number | null>(null);
  readonly clienteId = signal<number | null>(null);
  readonly indirizzoId = signal<number | null>(null);
  readonly preferitoId = signal<number | null>(null);
  readonly ore = signal<string | number>('');
  readonly nonPrimaDel = signal('');
  readonly entroIl = signal('');
  readonly note = signal('');
  readonly cerca = signal('');
  readonly errore = signal('');
  readonly inCorso = signal(false);
  private readonly originale = signal<LavoroDaFare | null>(null);
  private readonly dipendenti = signal<PersonaGriglia[]>([]);
  private readonly passo = computed(() => this.cataloghiSrv.cataloghi()?.passoMinuti ?? 15);
  readonly passoOre = computed(() => this.passo() / 60);

  /** Le attività attive, più quella della voce anche se nel frattempo disattivata. */
  readonly opzioniAttivita = computed(() => {
    const elenco = [...(this.cataloghiSrv.cataloghi()?.attivita ?? [])];
    const v = this.originale();
    if (v && !elenco.some((a) => a.id === v.tipoAttivitaId)) elenco.push({ id: v.tipoAttivitaId, nome: v.tipoAttivitaNome });
    return elenco;
  });
  /** I clienti attivi, più cliente e indirizzo della voce anche se nel frattempo disattivati. */
  readonly clienti = computed<ClienteOperatore[]>(() => {
    const elenco = this.clientiSrv.clienti() ?? [];
    const v = this.originale();
    if (!v) return elenco;
    const attuale = elenco.find((c) => c.id === v.clienteId);
    if (attuale?.indirizzi.some((i) => i.id === v.indirizzoClienteId)) return elenco;
    const indirizzo = {
      id: v.indirizzoClienteId, etichetta: [v.indirizzoEtichetta, 'non più attivo'].filter(Boolean).join(' · '),
      indirizzoCompleto: v.indirizzo, latitudine: null, longitudine: null, noteAccesso: null, predefinito: false,
    };
    return attuale
      ? elenco.map((c) => (c === attuale ? { ...c, indirizzi: [...c.indirizzi, indirizzo] } : c))
      : [...elenco, { id: v.clienteId, nome: v.clienteNome, indirizzi: [indirizzo] }];
  });
  readonly cliente = computed(() => this.clienti().find((c) => c.id === this.clienteId()) ?? null);
  readonly clientiTrovati = computed(() => {
    const q = normalizza(this.cerca());
    return this.clienti().filter((c) => !q || normalizza(c.nome).includes(q)).slice(0, 30);
  });
  /** Chi registra ore ed è attivo, più il preferito della voce. */
  readonly persone = computed(() => {
    const elenco = [...this.dipendenti()];
    const v = this.originale();
    if (v?.dipendentePreferitoId && !elenco.some((p) => p.dipendenteId === v.dipendentePreferitoId))
      elenco.push({ dipendenteId: v.dipendentePreferitoId, nome: v.dipendentePreferitoNome ?? 'Dipendente', cognome: '' });
    return elenco;
  });

  /** La stima in minuti; 0 se il campo è vuoto o non è un numero positivo. */
  readonly minuti = computed(() => {
    const ore = Number(String(this.ore()).replace(',', '.'));
    return Number.isFinite(ore) && ore > 0 ? Math.round(ore * 60 * 1000) / 1000 : 0;
  });
  readonly erroreOre = computed(() => {
    if (String(this.ore()) === '') return '';
    if (this.minuti() === 0) return 'La stima deve essere maggiore di zero';
    return this.minuti() % this.passo() === 0 ? '' : `La stima va a passi di ${numeroIt(this.passoOre())} ore`;
  });
  readonly dateInvertite = computed(() => !!this.nonPrimaDel() && !!this.entroIl() && this.entroIl() < this.nonPrimaDel());
  readonly valido = computed(() =>
    !!this.descrizione().trim() && this.tipoAttivitaId() !== null && this.clienteId() !== null && this.indirizzoId() !== null
    && this.minuti() > 0 && !this.erroreOre() && !this.dateInvertite());

  constructor() {
    addIcons({ add, trashOutline });
  }

  async ngOnInit() {
    const v = this.voce;
    if (v) {
      this.originale.set(v);
      this.descrizione.set(v.descrizione);
      this.tipoAttivitaId.set(v.tipoAttivitaId);
      this.clienteId.set(v.clienteId);
      this.indirizzoId.set(v.indirizzoClienteId);
      this.preferitoId.set(v.dipendentePreferitoId);
      this.ore.set(v.stimaMinuti / 60);
      this.nonPrimaDel.set(v.nonPrimaDel ?? '');
      this.entroIl.set(v.entroIl ?? '');
      this.note.set(v.note ?? '');
    }
    try {
      const [dipendenti] = await Promise.all([this.anagrafiche.dipendenti(), this.cataloghiSrv.carica(), this.clientiSrv.carica()]);
      this.dipendenti.set(dipendenti.filter((d) => d.attivo && d.registraOre)
        .map((d) => ({ dipendenteId: d.id, nome: d.nome, cognome: d.cognome })));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  scegliCliente(c: ClienteOperatore) {
    this.clienteId.set(c.id);
    const predefinito = c.indirizzi.find((i) => i.predefinito) ?? (c.indirizzi.length === 1 ? c.indirizzi[0] : null);
    this.indirizzoId.set(predefinito?.id ?? null);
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

  richiesta(): LavoroDaFareInput {
    return {
      tipoAttivitaId: this.tipoAttivitaId()!,
      descrizione: this.descrizione().trim(),
      clienteId: this.clienteId()!,
      indirizzoClienteId: this.indirizzoId()!,
      dipendentePreferitoId: this.preferitoId(),
      stimaMinuti: this.minuti(),
      nonPrimaDel: this.nonPrimaDel() || null,
      entroIl: this.entroIl() || null,
      note: this.note().trim() || null,
    };
  }

  indietro() { return this.modali.dismiss(undefined, 'annulla'); }

  salva() {
    const v = this.originale();
    return this.esegui(() => (v ? this.api.modificaVoce(v.id, this.richiesta()) : this.api.creaVoce(this.richiesta())), 'Lavoro salvato');
  }

  chiudiVoce() { return this.esegui(() => this.api.chiudiVoce(this.originale()!.id), 'Lavoro chiuso'); }
  riapri() { return this.esegui(() => this.api.riapriVoce(this.originale()!.id), 'Lavoro riaperto'); }

  async elimina() {
    const v = this.originale()!;
    const a = await this.alert.create({
      header: 'Eliminare il lavoro dalla lista?',
      message: v.descrizione,
      buttons: [{ text: 'Indietro', role: 'cancel' }, { text: 'Elimina', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-azione' } }],
    });
    await a.present();
    if ((await a.onDidDismiss()).role === 'destructive') await this.esegui(() => this.api.eliminaVoce(v.id), 'Lavoro eliminato');
  }

  private async esegui(azione: () => Promise<unknown>, messaggio: string) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
      await this.modali.dismiss(messaggio, 'salvato');
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

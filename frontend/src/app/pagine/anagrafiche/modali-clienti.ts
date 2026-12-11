import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { addIcons } from 'ionicons';
import { add, mapOutline, refreshOutline } from 'ionicons/icons';
import {
  AlertController, IonBadge, IonButton, IonButtons, IonContent, IonHeader, IonIcon, IonInput, IonItem, IonLabel,
  IonList, IonListHeader, IonNote, IonSelect, IonSelectOption, IonText, IonTextarea, IonTitle, IonToggle, IonToolbar,
  ModalController,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { descrizioneCanone, fineMese, inizioMese, meseDaData, meseValido } from '../../core/canoni';
import {
  Cliente, ContrattoCanone, ContrattoCanoneInput, IndirizzoCliente, IndirizzoInput, TipoAttivita, TipoCliente, urlMaps,
} from '../../core/modelli';
import { LookupNuovoDirective, NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';
import { EsitoModale, numero } from './modali';

const km = new Intl.NumberFormat('it-IT', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

/** Badge dello stato della distanza di un indirizzo. */
export function statoDistanza(i: Pick<IndirizzoCliente, 'statoDistanza' | 'distanzaKm'>): { testo: string; colore: string } {
  switch (i.statoDistanza) {
    case 'Calcolata': return { testo: `${km.format(i.distanzaKm ?? 0)} km`, colore: 'success' };
    case 'Manuale': return { testo: `${km.format(i.distanzaKm ?? 0)} km · manuale`, colore: 'tertiary' };
    case 'NonTrovato': return { testo: 'non trovato', colore: 'danger' };
    default: return { testo: 'da calcolare', colore: 'warning' };
  }
}

const vuoto = (s: string | null | undefined) => s?.trim() || null;

/** Campi postali comuni a indirizzi dei clienti e sede. */
export class CampiIndirizzo {
  etichetta = ''; via = ''; cap = ''; comune = ''; provincia = ''; noteAccesso = '';

  carica(i: Partial<Record<'etichetta' | 'via' | 'cap' | 'comune' | 'provincia' | 'noteAccesso', string | null>>) {
    Object.assign(this, {
      etichetta: i.etichetta ?? '', via: i.via ?? '', cap: i.cap ?? '', comune: i.comune ?? '',
      provincia: i.provincia ?? '', noteAccesso: i.noteAccesso ?? '',
    });
  }

  valido() {
    return !!this.via.trim() && /^\d{5}$/.test(this.cap.trim()) && !!this.comune.trim() && /^[A-Za-z]{2}$/.test(this.provincia.trim());
  }

  input(): IndirizzoInput {
    return {
      etichetta: vuoto(this.etichetta), via: this.via.trim(), cap: this.cap.trim(), comune: this.comune.trim(),
      provincia: this.provincia.trim().toUpperCase(), noteAccesso: vuoto(this.noteAccesso),
    };
  }
}

const campiIndirizzoTpl = `
  <ion-item><ion-input label="Etichetta (es. Villa, Casa al mare)" labelPlacement="floating" maxlength="60" [(ngModel)]="campi.etichetta" data-testid="campo-etichetta" /></ion-item>
  <ion-item><ion-input label="Via e civico" labelPlacement="floating" maxlength="150" [(ngModel)]="campi.via" data-testid="campo-via" /></ion-item>
  <ion-item><ion-input label="CAP" labelPlacement="floating" inputmode="numeric" maxlength="5" [(ngModel)]="campi.cap" data-testid="campo-cap" /></ion-item>
  <ion-item><ion-input label="Comune" labelPlacement="floating" maxlength="80" [(ngModel)]="campi.comune" data-testid="campo-comune" /></ion-item>
  <ion-item><ion-input label="Provincia (sigla)" labelPlacement="floating" maxlength="2" [(ngModel)]="campi.provincia" data-testid="campo-provincia" /></ion-item>
  <ion-item>
    <ion-textarea label="Note di accesso (cancello, chiavi, cane…)" labelPlacement="floating" maxlength="500" autoGrow
      [(ngModel)]="campi.noteAccesso" data-testid="campo-note-accesso" />
  </ion-item>`;

const IMPORT_INDIRIZZO = [
  FormsModule, IonHeader, IonToolbar, IonTitle, IonButtons, IonButton, IonContent, IonList, IonItem,
  IonInput, IonTextarea, IonToggle, IonText, IonNote,
];
const IMPORT = [...IMPORT_INDIRIZZO, IonListHeader, IonLabel, IonBadge, IonIcon, IonSelect, IonSelectOption];

// --- Indirizzo ---

@Component({
  selector: 'app-modale-indirizzo',
  imports: IMPORT_INDIRIZZO,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="annulla()">Annulla</ion-button></ion-buttons>
        <ion-title>{{ dato ? 'Indirizzo' : 'Nuovo indirizzo' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="salva()" [disabled]="inCorso() || !campi.valido()" data-testid="salva-indirizzo">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <ion-list lines="full">
        ${campiIndirizzoTpl}
        <ion-item>
          <ion-toggle [(ngModel)]="predefinito" [disabled]="!!dato?.predefinito && !!dato?.attivo" data-testid="campo-predefinito">
            Indirizzo predefinito
          </ion-toggle>
        </ion-item>
        @if (dato) { <ion-item><ion-toggle [(ngModel)]="attivo">Attivo</ion-toggle></ion-item> }
      </ion-list>
      @if (dato) {
        <ion-note class="ion-padding-horizontal">Cambiando via, CAP o comune la distanza viene ricalcolata.</ion-note>
      }
      @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }
      @if (dato) {
        <div class="ion-padding">
          <ion-button expand="block" fill="outline" color="danger" (click)="elimina()" data-testid="elimina-indirizzo">Elimina</ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleIndirizzo {
  private readonly modali = inject(ModalController);
  private readonly api = inject(AnagraficheService);
  /** componentProps: indirizzo da modificare, oppure cliente a cui aggiungerlo. */
  dato?: IndirizzoCliente;
  clienteId!: number;
  readonly campi = new CampiIndirizzo();
  predefinito = false; attivo = true;
  readonly errore = signal('');
  readonly inCorso = signal(false);

  ngOnInit() {
    if (!this.dato) return;
    this.campi.carica(this.dato);
    this.predefinito = this.dato.predefinito;
    this.attivo = this.dato.attivo;
  }

  annulla() { return this.modali.dismiss(undefined, 'annulla'); }

  salva() {
    const x: IndirizzoInput = { ...this.campi.input(), predefinito: this.predefinito, attivo: this.attivo };
    return this.esegui(() => this.api.salvaIndirizzo(x, this.dato ? { id: this.dato.id } : { clienteId: this.clienteId }), 'salvato');
  }

  elimina() { return this.esegui(() => this.api.eliminaIndirizzo(this.dato!.id), 'eliminato'); }

  private async esegui(azione: () => Promise<unknown>, esito: EsitoModale) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.modali.dismiss(await azione(), esito);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

// --- Canone ---

@Component({
  selector: 'app-modale-canone',
  imports: [...IMPORT_INDIRIZZO, IonSelect, IonSelectOption, LookupNuovoDirective],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="annulla()">Annulla</ion-button></ion-buttons>
        <ion-title>{{ dato ? 'Canone' : 'Nuovo canone' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva-canone">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <ion-list lines="full">
        <ion-item>
          <ion-input label="Importo mensile (€, IVA esclusa)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.01"
            [(ngModel)]="importo" data-testid="campo-importo-canone" />
        </ion-item>
        <ion-item>
          <ion-input label="Da (mese)" labelPlacement="floating" type="month" placeholder="aaaa-mm" [(ngModel)]="dal" data-testid="campo-canone-dal" />
        </ion-item>
        <ion-item>
          <ion-input label="Fino a (mese, facoltativo)" labelPlacement="floating" type="month" placeholder="aaaa-mm" [(ngModel)]="al"
            data-testid="campo-canone-al" helperText="Vuoto = a tempo indeterminato" />
        </ion-item>
        <ion-item>
          <ion-select label="Attività comprese" interface="popover" [multiple]="true" [value]="attivitaIds"
            appLookupNuovo="attivita" (scelto)="attivitaIds = $any($event)" (creato)="aggiungiAttivita($any($event))"
            data-testid="campo-attivita-comprese">
            @for (t of attivita(); track t.id) { <ion-select-option [value]="t.id">{{ t.nome }}</ion-select-option> }
            @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item><ion-toggle [(ngModel)]="comprendeTrasferte" data-testid="campo-trasferte-comprese">Trasferte comprese</ion-toggle></ion-item>
        <ion-item><ion-toggle [(ngModel)]="comprendeAttrezzature" data-testid="campo-attrezzature-comprese">Attrezzature e materiali compresi</ion-toggle></ion-item>
        <ion-item><ion-textarea label="Note" labelPlacement="floating" maxlength="500" autoGrow [(ngModel)]="note" /></ion-item>
      </ion-list>
      <ion-note class="ion-padding-horizontal">
        Il canone del primo mese è intero: per un rateo cambia l'importo nel report del mese. Le attività non comprese, e
        trasferte e attrezzature se non comprese, si addebitano a parte come extra canone.
      </ion-note>
      @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }
      @if (dato) {
        <div class="ion-padding">
          <ion-button expand="block" fill="outline" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina-canone">Elimina</ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleCanone {
  private readonly modali = inject(ModalController);
  private readonly api = inject(AnagraficheService);
  /** componentProps: contratto da modificare, oppure cliente a cui aggiungerlo. */
  dato?: ContrattoCanone;
  clienteId!: number;
  readonly attivita = signal<TipoAttivita[]>([]);
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;
  aggiungiAttivita(t: TipoAttivita): void { this.attivita.update((elenco) => [...elenco, t]); }
  readonly errore = signal('');
  readonly inCorso = signal(false);

  importo: number | string | null = null; dal = ''; al = ''; note = '';
  attivitaIds: number[] = []; comprendeTrasferte = true; comprendeAttrezzature = false;

  async ngOnInit() {
    const d = this.dato;
    if (d) {
      Object.assign(this, {
        importo: d.importoMensile, dal: meseDaData(d.dal), al: d.al ? meseDaData(d.al) : '', note: d.note ?? '',
        attivitaIds: d.attivita.map((a) => a.id), comprendeTrasferte: d.comprendeTrasferte, comprendeAttrezzature: d.comprendeAttrezzature,
      });
    }
    try {
      const tutte = await this.api.tipiAttivita();
      this.attivita.set(tutte.filter((t) => t.attivo || this.attivitaIds.includes(t.id)));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  valido() {
    const importo = numero(this.importo);
    return importo !== null && importo > 0 && meseValido(this.dal)
      && (!this.al.trim() || (meseValido(this.al) && this.al.trim() >= this.dal.trim()));
  }

  annulla() { return this.modali.dismiss(undefined, 'annulla'); }

  salva() {
    const x: ContrattoCanoneInput = {
      importoMensile: numero(this.importo)!, dal: inizioMese(this.dal), al: this.al.trim() ? fineMese(this.al) : null,
      comprendeTrasferte: this.comprendeTrasferte, comprendeAttrezzature: this.comprendeAttrezzature,
      note: vuoto(this.note), attivitaIds: this.attivitaIds,
    };
    return this.esegui(() => this.api.salvaCanone(x, this.dato ? { id: this.dato.id } : { clienteId: this.clienteId }), 'salvato');
  }

  elimina() { return this.esegui(() => this.api.eliminaCanone(this.dato!.id), 'eliminato'); }

  private async esegui(azione: () => Promise<unknown>, esito: EsitoModale) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.modali.dismiss(await azione(), esito);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

// --- Cliente ---

@Component({
  selector: 'app-modale-cliente',
  imports: IMPORT,
  styles: `.disattivo { opacity: 0.55; } .azioni { display: flex; flex-wrap: wrap; gap: 4px; padding: 0 16px 8px; }`,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-button (click)="chiudi()">{{ dato ? 'Chiudi' : 'Annulla' }}</ion-button></ion-buttons>
        <ion-title>{{ dato ? 'Cliente' : 'Nuovo cliente' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button strong (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva">Salva</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      @if (cliente()?.daVerificare) {
        <ion-item color="warning" lines="none" data-testid="banner-da-verificare">
          <ion-label class="ion-text-wrap">Suggerito da un operatore: completa i dati e conferma, oppure uniscilo a un cliente esistente.</ion-label>
        </ion-item>
        <div class="azioni ion-padding-top">
          <ion-button size="small" (click)="conferma()" [disabled]="inCorso()" data-testid="conferma">Conferma</ion-button>
          <ion-button size="small" fill="outline" (click)="unisci()" [disabled]="inCorso()" data-testid="unisci">Unisci a…</ion-button>
        </div>
      }

      <ion-list lines="full">
        <ion-item>
          <ion-select label="Tipo" interface="popover" [(ngModel)]="tipo" data-testid="campo-tipo">
            @for (t of tipi; track t) { <ion-select-option [value]="t">{{ t }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-input [label]="tipo === 'Privato' ? 'Nome e cognome' : 'Ragione sociale'" labelPlacement="floating" maxlength="120"
            [(ngModel)]="nome" data-testid="campo-nome" />
        </ion-item>
        <ion-item><ion-toggle [(ngModel)]="addebitaTrasferta" data-testid="campo-trasferta">Addebita la trasferta</ion-toggle></ion-item>
        @if (dato) { <ion-item><ion-toggle [(ngModel)]="attivo">Attivo</ion-toggle></ion-item> }

        <ion-list-header>Dati fiscali (facoltativi)</ion-list-header>
        <ion-item><ion-input label="Partita IVA" labelPlacement="floating" inputmode="numeric" maxlength="11" [(ngModel)]="partitaIva" data-testid="campo-partita-iva" /></ion-item>
        <ion-item><ion-input label="Codice fiscale" labelPlacement="floating" maxlength="16" [(ngModel)]="codiceFiscale" data-testid="campo-codice-fiscale" /></ion-item>
        <ion-item><ion-input label="Codice SDI" labelPlacement="floating" maxlength="7" [(ngModel)]="codiceSdi" /></ion-item>
        <ion-item><ion-input label="PEC" labelPlacement="floating" type="email" inputmode="email" maxlength="256" [(ngModel)]="pec" /></ion-item>

        <ion-list-header>Contatti</ion-list-header>
        <ion-item><ion-input label="Email" labelPlacement="floating" type="email" inputmode="email" maxlength="256" [(ngModel)]="email" /></ion-item>
        <ion-item><ion-input label="Telefono" labelPlacement="floating" type="tel" inputmode="tel" maxlength="30" [(ngModel)]="telefono" /></ion-item>
        <ion-item><ion-textarea label="Note" labelPlacement="floating" maxlength="1000" autoGrow [(ngModel)]="note" /></ion-item>

        @if (!dato) {
          <ion-list-header>Indirizzo</ion-list-header>
          ${campiIndirizzoTpl}
        }
      </ion-list>
      @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }

      @if (cliente(); as c) {
        <ion-list lines="full">
          <ion-list-header>
            <ion-label>Indirizzi</ion-label>
            <ion-button (click)="apriIndirizzo()" data-testid="nuovo-indirizzo"><ion-icon slot="start" name="add" />Aggiungi</ion-button>
          </ion-list-header>
          @for (i of c.indirizzi; track i.id) {
            <ion-item button (click)="apriIndirizzo(i)" [class.disattivo]="!i.attivo" [detail]="false" data-testid="indirizzo">
              <ion-label class="ion-text-wrap">
                <h3>{{ i.etichetta ?? i.indirizzoCompleto }}@if (i.predefinito) { <ion-note> · predefinito</ion-note> }</h3>
                @if (i.etichetta) { <p>{{ i.indirizzoCompleto }}</p> }
                @if (i.noteAccesso) { <p>{{ i.noteAccesso }}</p> }
                @if (i.statoDistanza === 'NonTrovato') {
                  <p><ion-text color="danger">Distanza non calcolata: correggi l'indirizzo o inseriscila a mano</ion-text></p>
                }
              </ion-label>
              @if (!i.attivo) { <ion-badge slot="end" color="medium">disattivato</ion-badge> }
              <ion-badge slot="end" [color]="stato(i).colore" data-testid="stato-distanza">{{ stato(i).testo }}</ion-badge>
            </ion-item>
            <div class="azioni">
              <ion-button size="small" fill="clear" (click)="ricalcola(i)" [disabled]="inCorso()" data-testid="ricalcola">
                <ion-icon slot="start" name="refresh-outline" />Ricalcola
              </ion-button>
              <ion-button size="small" fill="clear" (click)="distanzaManuale(i)" [disabled]="inCorso()" data-testid="distanza-manuale">
                Distanza manuale
              </ion-button>
              @if (i.latitudine !== null && i.longitudine !== null) {
                <ion-button size="small" fill="clear" [href]="maps(i)" target="_blank" rel="noopener" data-testid="apri-maps">
                  <ion-icon slot="start" name="map-outline" />Apri in Maps
                </ion-button>
              }
            </div>
          }
        </ion-list>
        <ion-list lines="full" data-testid="sezione-canone">
          <ion-list-header>
            <ion-label>Canone mensile</ion-label>
            <ion-button (click)="apriCanone()" data-testid="nuovo-canone"><ion-icon slot="start" name="add" />Aggiungi</ion-button>
          </ion-list-header>
          @for (k of canoni(); track k.id) {
            <ion-item button (click)="apriCanone(k)" [detail]="false" data-testid="canone">
              <ion-label class="ion-text-wrap">
                <h3>{{ descrizione(k) }}</h3>
                <p>{{ comprende(k) }}</p>
              </ion-label>
            </ion-item>
          } @empty {
            <ion-item lines="none"><ion-label color="medium">Nessun canone: il cliente si fattura a consuntivo.</ion-label></ion-item>
          }
        </ion-list>
        <div class="ion-padding">
          <ion-button expand="block" fill="outline" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina">Elimina</ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleCliente {
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly api = inject(AnagraficheService);

  /** componentProps: cliente da aprire (assente = nuovo). */
  dato?: Cliente;
  /** componentProps: nome proposto per il nuovo cliente (il testo cercato in un modulo). */
  nomeIniziale = '';
  /** Stato corrente del cliente aperto, aggiornato dopo ogni azione sugli indirizzi. */
  readonly cliente = signal<Cliente | null>(null);
  readonly canoni = signal<ContrattoCanone[]>([]);
  readonly tipi: TipoCliente[] = ['Privato', 'Azienda', 'Condominio', 'Ente'];
  readonly errore = signal('');
  readonly inCorso = signal(false);
  /** Le azioni sugli indirizzi salvano subito: alla chiusura l'elenco va riletto. */
  private modificato = false;

  tipo: TipoCliente = 'Privato'; nome = ''; addebitaTrasferta = true; attivo = true;
  partitaIva = ''; codiceFiscale = ''; codiceSdi = ''; pec = ''; email = ''; telefono = ''; note = '';
  readonly campi = new CampiIndirizzo();

  constructor() {
    addIcons({ add, refreshOutline, mapOutline });
  }

  ngOnInit() {
    if (!this.dato) {
      this.nome = this.nomeIniziale;
      return;
    }
    this.imposta(this.dato);
    void this.caricaCanoni();
  }

  stato = statoDistanza;
  descrizione = descrizioneCanone;

  /** "Comprende: Tosatura prato, Pulizia aiuole · trasferte". */
  comprende(k: ContrattoCanone) {
    const voci = [k.attivita.map((a) => a.nome).join(', '), k.comprendeTrasferte ? 'trasferte' : '', k.comprendeAttrezzature ? 'attrezzature e materiali' : '']
      .filter(Boolean);
    return voci.length ? `Comprende: ${voci.join(' · ')}` : 'Non comprende nulla: tutto è extra canone';
  }

  async apriCanone(k?: ContrattoCanone) {
    const m = await this.modali.create({ component: ModaleCanone, componentProps: { dato: k, clienteId: this.dato!.id } });
    await m.present();
    const { role } = await m.onWillDismiss();
    if (role === 'salvato' || role === 'eliminato') await this.caricaCanoni();
  }

  private async caricaCanoni() {
    const k = await this.azione(() => this.api.canoniCliente(this.dato!.id));
    if (k) this.canoni.set(k);
  }
  maps(i: IndirizzoCliente) { return urlMaps(i.latitudine!, i.longitudine!); }

  valido() { return !!this.nome.trim() && (!!this.dato || this.campi.valido()); }

  chiudi() { return this.modali.dismiss(undefined, this.modificato ? 'salvato' : 'annulla'); }

  async salva() {
    const c = await this.azione(() => this.api.salvaCliente({
      tipo: this.tipo, nome: this.nome.trim(), addebitaTrasferta: this.addebitaTrasferta, attivo: this.attivo,
      partitaIva: vuoto(this.partitaIva), codiceFiscale: vuoto(this.codiceFiscale), codiceSdi: vuoto(this.codiceSdi),
      pec: vuoto(this.pec), email: vuoto(this.email), telefono: vuoto(this.telefono), note: vuoto(this.note),
      indirizzi: this.dato ? undefined : [{ ...this.campi.input(), predefinito: true }],
    }, this.dato?.id));
    if (c) await this.modali.dismiss(c, 'salvato');
  }

  async conferma() {
    const c = await this.azione(() => this.api.confermaCliente(this.dato!.id));
    if (c) this.imposta(c);
  }

  /** Il cliente suggerito confluisce in uno esistente (indirizzi e interventi) e viene eliminato. */
  async unisci() {
    let altri: Cliente[];
    try {
      altri = (await this.api.clienti({ attivi: true })).filter((x) => x.id !== this.dato!.id);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return;
    }
    if (!altri.length) {
      this.errore.set('Non ci sono altri clienti a cui unirlo');
      return;
    }
    const a = await this.alert.create({
      header: `Unisci "${this.dato!.nome}" a…`,
      message: 'Indirizzi e interventi passano al cliente scelto; questo cliente viene eliminato.',
      inputs: altri.map((x) => ({ type: 'radio' as const, label: x.nome, value: x.id })),
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Unisci', role: 'confirm' }],
    });
    await a.present();
    const { role, data } = await a.onDidDismiss<{ values?: number }>();
    const dest = data?.values;
    if (role !== 'confirm' || dest === undefined) return;
    const c = await this.azione(() => this.api.unisciCliente(this.dato!.id, dest));
    if (c) await this.modali.dismiss(c, 'salvato');
  }

  async elimina() {
    const disattivato = await this.azione(() => this.api.eliminaCliente(this.dato!.id));
    if (disattivato !== undefined) await this.modali.dismiss(disattivato, 'eliminato');
  }

  async apriIndirizzo(i?: IndirizzoCliente) {
    const m = await this.modali.create({ component: ModaleIndirizzo, componentProps: { dato: i, clienteId: this.dato!.id } });
    await m.present();
    const { role, data } = await m.onWillDismiss();
    if (role !== 'salvato' && role !== 'eliminato') return;
    if (role === 'eliminato' && data === true) this.errore.set('Indirizzo usato negli interventi: è stato disattivato invece che eliminato');
    await this.ricarica();
  }

  async ricalcola(i: IndirizzoCliente) {
    if (await this.azione(() => this.api.ricalcolaIndirizzo(i.id))) await this.ricarica();
  }

  async distanzaManuale(i: IndirizzoCliente) {
    const manuale = i.statoDistanza === 'Manuale';
    const a = await this.alert.create({
      header: 'Distanza dalla sede',
      subHeader: i.indirizzoCompleto,
      message: 'Km di sola andata. Una distanza manuale non viene più sovrascritta dai ricalcoli.',
      inputs: [{ name: 'km', type: 'number', min: 0, attributes: { step: '0.1', inputmode: 'decimal' }, value: i.distanzaKm ?? '', placeholder: 'km' }],
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        ...(manuale ? [{ text: 'Torna al calcolo automatico', role: 'automatico' }] : []),
        { text: 'Salva', role: 'confirm' },
      ],
    });
    await a.present();
    const { role, data } = await a.onDidDismiss<{ values: { km: string } }>();
    let distanza: number | null;
    if (role === 'automatico') distanza = null;
    else if (role === 'confirm' && numero(data?.values.km) !== null) distanza = Math.round(numero(data!.values.km)! * 10) / 10;
    else return;
    if (await this.azione(() => this.api.distanzaManuale(i.id, distanza))) await this.ricarica();
  }

  private async ricarica() {
    this.modificato = true;
    const c = await this.azione(() => this.api.cliente(this.dato!.id));
    if (c) this.cliente.set(c);
  }

  private imposta(c: Cliente) {
    this.dato = c;
    this.cliente.set(c);
    Object.assign(this, {
      tipo: c.tipo, nome: c.nome, addebitaTrasferta: c.addebitaTrasferta, attivo: c.attivo,
      partitaIva: c.partitaIva ?? '', codiceFiscale: c.codiceFiscale ?? '', codiceSdi: c.codiceSdi ?? '',
      pec: c.pec ?? '', email: c.email ?? '', telefono: c.telefono ?? '', note: c.note ?? '',
    });
  }

  /** Esegue una chiamata mostrando l'eventuale errore; `undefined` se fallita. */
  private async azione<T>(f: () => Promise<T>): Promise<T | undefined> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const r = await f();
      this.modificato = true;
      return r;
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return undefined;
    } finally {
      this.inCorso.set(false);
    }
  }
}


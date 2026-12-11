import { Component, type OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton, IonButtons, IonContent, IonHeader, IonInput, IonItem, IonLabel, IonList, IonNote,
  IonSegment, IonSegmentButton, IonSelect, IonSelectOption, IonText, IonTitle, IonToggle, IonToolbar, ModalController,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { PianificazioneService } from '../../core/pianificazione.service';
import { LookupNuovoDirective, NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';
import { InvitoDipendente } from './invito-dipendente';
import type { Attrezzatura, Dipendente, Mezzo, Ruolo, TipoAttivita, TipoCosto, UnitaMisura } from '../../core/modelli';

/** Esito di una modale: `salvato` (con il nuovo stato) o `eliminato`; `undefined` se annullata. */
export type EsitoModale = 'salvato' | 'eliminato';

/** Converte il valore di un ion-input numerico ('' o null → null). */
export const numero = (v: unknown): number | null =>
  v === '' || v === null || v === undefined || Number.isNaN(Number(v)) ? null : Number(v);

const IMPORT_COMUNI = [
  FormsModule, IonHeader, IonToolbar, IonTitle, IonButtons, IonButton, IonContent, IonList, IonItem,
  IonInput, IonText,
];

/** Base comune: salvataggio con messaggio d'errore e chiusura della modale. */
abstract class Modale {
  protected readonly modal = inject(ModalController);
  protected readonly api = inject(AnagraficheService);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  annulla() { return this.modal.dismiss(undefined, 'annulla'); }

  protected async esegui(azione: () => Promise<unknown>, esito: EsitoModale) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const r = await azione();
      await this.modal.dismiss(r, esito);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

const intestazione = `
  <ion-header>
    <ion-toolbar>
      <ion-buttons slot="start"><ion-button (click)="annulla()">Annulla</ion-button></ion-buttons>
      <ion-title>{{ titolo() }}</ion-title>
      <ion-buttons slot="end">
        <ion-button strong (click)="salva()" [disabled]="inCorso() || !valido()" data-testid="salva">Salva</ion-button>
      </ion-buttons>
    </ion-toolbar>
  </ion-header>`;

const erroreTpl = `@if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal" data-testid="errore">{{ errore() }}</p></ion-text> }`;

// --- Dipendente ---

@Component({
  selector: 'app-modale-dipendente',
  imports: [...IMPORT_COMUNI, IonSegment, IonSegmentButton, IonLabel, IonToggle, IonNote, InvitoDipendente],
  template: `${intestazione}
    <ion-content>
      <ion-list lines="full">
        <ion-item><ion-input label="Nome" labelPlacement="floating" [(ngModel)]="nome" data-testid="campo-nome" /></ion-item>
        <ion-item><ion-input label="Cognome" labelPlacement="floating" [(ngModel)]="cognome" data-testid="campo-cognome" /></ion-item>
        <ion-item>
          <ion-input label="Email" labelPlacement="floating" type="email" inputmode="email" [(ngModel)]="email" data-testid="campo-email" />
        </ion-item>
        @if (dato && dato.collegato) {
          <ion-item lines="none"><ion-note>Cambiando l'email il dipendente dovrà accedere di nuovo con il nuovo indirizzo.</ion-note></ion-item>
        }
        <ion-item>
          <ion-segment [(ngModel)]="ruolo" data-testid="campo-ruolo">
            <ion-segment-button value="Operatore"><ion-label>Operatore</ion-label></ion-segment-button>
            <ion-segment-button value="Amministratore"><ion-label>Amministratore</ion-label></ion-segment-button>
          </ion-segment>
        </ion-item>
        <ion-item><ion-toggle [(ngModel)]="registraOre" data-testid="campo-registra-ore">Registra ore di lavoro</ion-toggle></ion-item>
        <ion-item>
          <ion-input label="Tariffa oraria al cliente (€/h)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.01"
            [(ngModel)]="costoOrario" data-testid="campo-costo-orario"
            [helperText]="registraOre ? 'Obbligatoria per chi registra ore' : ''" />
        </ion-item>
        <ion-item>
          <ion-input label="Costo interno (€/h, facoltativo)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.01"
            [(ngModel)]="costoInternoOrario" helperText="Serve solo per la marginalità" />
        </ion-item>
        @if (registraOre) {
          <ion-item>
            <ion-input label="Ore di lavoro al giorno" labelPlacement="floating" type="number" inputmode="decimal" min="0.5" max="24" step="0.5"
              [(ngModel)]="oreGiornata" data-testid="campo-ore-giornata" helperText="Capienza giornaliera nella pianificazione" />
          </ion-item>
        }
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding">
          @if (dato.attivo && !dato.collegato) { <app-invito-dipendente [dipendenteId]="dato.id" /> }
          <ion-button expand="block" fill="outline" [color]="dato.attivo ? 'danger' : 'primary'" (click)="impostaAttivo()" data-testid="attiva-disattiva">
            {{ dato.attivo ? 'Disattiva' : 'Riattiva' }}
          </ion-button>
          @if (dato.registraOre) {
            <ion-button expand="block" fill="clear" color="medium" (click)="revocaCalendario()" [disabled]="inCorso() || revocato()"
              data-testid="revoca-calendario">
              {{ revocato() ? 'Link del calendario revocato' : 'Revoca il link del calendario' }}
            </ion-button>
          }
        </div>
      }
    </ion-content>`,
})
export class ModaleDipendente extends Modale {
  private readonly pianificazione = inject(PianificazioneService);
  readonly revocato = signal(false);

  /** Il feed di quel dipendente risponde 404 finché non ne genera uno nuovo; la scheda resta aperta. */
  async revocaCalendario() {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.pianificazione.revocaCalendario(this.dato!.id);
      this.revocato.set(true);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  /** Impostato da ModalController (componentProps). */
  dato?: Dipendente;
  titolo() { return this.dato ? 'Dipendente' : 'Nuovo dipendente'; }
  nome = ''; cognome = ''; email = ''; ruolo: Ruolo = 'Operatore'; registraOre = true;
  costoOrario: number | string | null = null; costoInternoOrario: number | string | null = null;
  oreGiornata: number | string | null = 8;

  ngOnInit() {
    const d = this.dato;
    if (!d) return;
    Object.assign(this, {
      nome: d.nome, cognome: d.cognome, email: d.email, ruolo: d.ruolo, registraOre: d.registraOre,
      costoOrario: d.costoOrario, costoInternoOrario: d.costoInternoOrario, oreGiornata: d.oreGiornata,
    });
  }

  valido() {
    return !!this.nome.trim() && !!this.cognome.trim() && /\S+@\S+\.\S+/.test(this.email)
      && (!this.registraOre || (numero(this.costoOrario) !== null && this.oreValide()));
  }

  private oreValide() {
    const ore = numero(this.oreGiornata);
    return ore !== null && ore > 0 && ore <= 24;
  }

  salva() {
    return this.esegui(() => this.api.salvaDipendente({
      nome: this.nome.trim(), cognome: this.cognome.trim(), email: this.email.trim(), ruolo: this.ruolo,
      registraOre: this.registraOre, costoOrario: numero(this.costoOrario), costoInternoOrario: numero(this.costoInternoOrario),
      // Il campo è nascosto per chi non registra ore: resta il valore salvato.
      oreGiornata: this.registraOre ? numero(this.oreGiornata)! : (this.dato?.oreGiornata ?? 8),
    }, this.dato?.id), 'salvato');
  }

  impostaAttivo() {
    const d = this.dato!;
    return this.esegui(() => this.api.impostaAttivoDipendente(d.id, !d.attivo), 'salvato');
  }
}

// --- Tipo di attività ---

@Component({
  selector: 'app-modale-attivita',
  imports: [...IMPORT_COMUNI, IonToggle],
  template: `${intestazione}
    <ion-content>
      <ion-list lines="full">
        <ion-item><ion-input label="Nome" labelPlacement="floating" [(ngModel)]="nome" data-testid="campo-nome" /></ion-item>
        <ion-item>
          <ion-input label="Tariffa oraria propria (€/h, facoltativa)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.01"
            [(ngModel)]="tariffaOraria" data-testid="campo-tariffa"
            helperText="Se indicata sostituisce la tariffa del dipendente" />
        </ion-item>
        @if (dato) { <ion-item><ion-toggle [(ngModel)]="attivo">Attiva</ion-toggle></ion-item> }
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding"><ion-button expand="block" fill="outline" color="danger" (click)="elimina()" data-testid="elimina">Elimina</ion-button></div>
      }
    </ion-content>`,
})
export class ModaleAttivita extends Modale {
  dato?: TipoAttivita;
  titolo() { return this.dato ? 'Attività' : 'Nuova attività'; }
  nome = ''; tariffaOraria: number | string | null = null; attivo = true;

  ngOnInit() {
    if (this.dato) Object.assign(this, { nome: this.dato.nome, tariffaOraria: this.dato.tariffaOraria, attivo: this.dato.attivo });
  }

  valido() { return !!this.nome.trim(); }

  salva() {
    return this.esegui(() => this.api.salvaTipoAttivita(
      { nome: this.nome.trim(), tariffaOraria: numero(this.tariffaOraria), attivo: this.attivo }, this.dato?.id), 'salvato');
  }

  elimina() { return this.esegui(() => this.api.elimina('tipi-attivita', this.dato!.id), 'eliminato'); }
}

// --- Unità di misura ---

@Component({
  selector: 'app-modale-unita-misura',
  imports: [...IMPORT_COMUNI, IonToggle, IonNote],
  template: `${intestazione}
    <ion-content>
      <ion-list lines="full">
        <ion-item>
          <ion-input label="Sigla (pz, sacco, m³…)" labelPlacement="floating" maxlength="15" [(ngModel)]="sigla" data-testid="campo-sigla" />
        </ion-item>
        <ion-item>
          <ion-input label="Descrizione (facoltativa)" labelPlacement="floating" maxlength="60" [(ngModel)]="descrizione"
            data-testid="campo-descrizione" />
        </ion-item>
        @if (dato) {
          <ion-item><ion-toggle [(ngModel)]="attivo">Attiva</ion-toggle></ion-item>
          <ion-item lines="none"><ion-note data-testid="avviso-sigla">La sigla cambia anche nei rapportini già registrati.</ion-note></ion-item>
        }
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding"><ion-button expand="block" fill="outline" color="danger" (click)="elimina()" data-testid="elimina">Elimina</ion-button></div>
      }
    </ion-content>`,
})
export class ModaleUnitaMisura extends Modale implements OnInit {
  dato?: UnitaMisura;
  titolo(): string { return this.dato ? 'Unità di misura' : 'Nuova unità di misura'; }
  sigla = ''; descrizione = ''; attivo = true;

  ngOnInit(): void {
    const d = this.dato;
    if (d) Object.assign(this, { sigla: d.sigla, descrizione: d.descrizione ?? '', attivo: d.attivo });
  }

  valido(): boolean { return !!this.sigla.trim(); }

  salva(): Promise<void> {
    return this.esegui(() => this.api.salvaUnitaMisura(
      { sigla: this.sigla.trim(), descrizione: this.descrizione.trim() || null, attivo: this.attivo }, this.dato?.id), 'salvato');
  }

  elimina(): Promise<void> { return this.esegui(() => this.api.elimina('unita-misura', this.dato!.id), 'eliminato'); }
}

// --- Attrezzatura o materiale ---

@Component({
  selector: 'app-modale-attrezzatura',
  imports: [...IMPORT_COMUNI, IonSegment, IonSegmentButton, IonLabel, IonToggle, IonSelect, IonSelectOption, LookupNuovoDirective],
  template: `${intestazione}
    <ion-content>
      <ion-list lines="full">
        <ion-item><ion-input label="Nome" labelPlacement="floating" [(ngModel)]="nome" data-testid="campo-nome" /></ion-item>
        <ion-item>
          <ion-segment [(ngModel)]="tipoCosto" data-testid="campo-tipo-costo">
            <ion-segment-button value="Orario" data-testid="tipo-orario"><ion-label>A ore</ion-label></ion-segment-button>
            <ion-segment-button value="Unitario" data-testid="tipo-unitario"><ion-label>A unità</ion-label></ion-segment-button>
          </ion-segment>
        </ion-item>
        @if (tipoCosto === 'Unitario') {
          <ion-item>
            <ion-select label="Unità di misura" labelPlacement="floating" interface="popover" [value]="unitaMisuraId"
              appLookupNuovo="unita-misura" (scelto)="unitaMisuraId = $any($event)" (creato)="aggiungiUnita($any($event))"
              data-testid="campo-unita">
              @for (u of scelte(); track u.id) {
                <ion-select-option [value]="u.id">{{ u.sigla }}{{ u.descrizione ? ' · ' + u.descrizione : '' }}</ion-select-option>
              }
              @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
            </ion-select>
          </ion-item>
        }
        <ion-item>
          <ion-input [label]="'Costo al cliente (€/' + unita() + ')'" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.01"
            [(ngModel)]="costo" data-testid="campo-costo" helperText="0 se l'uso va tracciato ma non addebitato" />
        </ion-item>
        @if (dato) { <ion-item><ion-toggle [(ngModel)]="attivo">Attiva</ion-toggle></ion-item> }
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding"><ion-button expand="block" fill="outline" color="danger" (click)="elimina()" data-testid="elimina">Elimina</ion-button></div>
      }
    </ion-content>`,
})
export class ModaleAttrezzatura extends Modale {
  dato?: Attrezzatura;
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;
  private readonly unitaDisponibili = signal<UnitaMisura[]>([]);
  /** Anagrafica delle unità nel suo ordine (componentProps); cresce con quelle create da qui. */
  set elencoUnita(elenco: UnitaMisura[]) { this.unitaDisponibili.set(elenco); }
  get elencoUnita(): UnitaMisura[] { return this.unitaDisponibili(); }
  aggiungiUnita(u: UnitaMisura): void { this.unitaDisponibili.update((elenco) => [...elenco, u]); }
  titolo() { return this.dato ? 'Attrezzatura' : 'Nuova attrezzatura'; }
  nome = ''; tipoCosto: TipoCosto = 'Orario'; unitaMisuraId: number | null = null; costo: number | string | null = null; attivo = true;

  ngOnInit() {
    const d = this.dato;
    if (d) Object.assign(this, {
      nome: d.nome, tipoCosto: d.tipoCosto, unitaMisuraId: d.tipoCosto === 'Unitario' ? d.unitaMisuraId : null,
      costo: d.costo, attivo: d.attivo,
    });
  }

  /** Unità attive senza le ore, più quella già usata anche se disattivata. */
  scelte(): UnitaMisura[] {
    return this.elencoUnita.filter((u) => !u.sistema && (u.attivo || u.id === this.dato?.unitaMisuraId));
  }

  unita(): string {
    return this.tipoCosto === 'Orario' ? 'h' : (this.scelte().find((u) => u.id === this.unitaMisuraId)?.sigla ?? 'unità');
  }

  valido() {
    return !!this.nome.trim() && numero(this.costo) !== null && (this.tipoCosto === 'Orario' || this.unitaMisuraId !== null);
  }

  salva() {
    return this.esegui(() => this.api.salvaAttrezzatura({
      nome: this.nome.trim(), tipoCosto: this.tipoCosto, costo: numero(this.costo)!,
      unitaMisuraId: this.tipoCosto === 'Orario' ? null : this.unitaMisuraId, attivo: this.attivo,
    }, this.dato?.id), 'salvato');
  }

  elimina() { return this.esegui(() => this.api.elimina('attrezzature', this.dato!.id), 'eliminato'); }
}

// --- Mezzo ---

@Component({
  selector: 'app-modale-mezzo',
  imports: [...IMPORT_COMUNI, IonToggle],
  template: `${intestazione}
    <ion-content>
      <ion-list lines="full">
        <ion-item><ion-input label="Nome" labelPlacement="floating" [(ngModel)]="nome" data-testid="campo-nome" /></ion-item>
        <ion-item><ion-input label="Targa (facoltativa)" labelPlacement="floating" maxlength="10" [(ngModel)]="targa" data-testid="campo-targa" /></ion-item>
        <ion-item>
          <ion-input label="Costo al km (€, facoltativo)" labelPlacement="floating" type="number" inputmode="decimal" min="0" step="0.001"
            [(ngModel)]="costoKm" data-testid="campo-costo-km" helperText="Se vuoto vale il costo al km predefinito delle impostazioni" />
        </ion-item>
        @if (dato) { <ion-item><ion-toggle [(ngModel)]="attivo">Attivo</ion-toggle></ion-item> }
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding"><ion-button expand="block" fill="outline" color="danger" (click)="elimina()" data-testid="elimina">Elimina</ion-button></div>
      }
    </ion-content>`,
})
export class ModaleMezzo extends Modale {
  dato?: Mezzo;
  titolo() { return this.dato ? 'Mezzo' : 'Nuovo mezzo'; }
  nome = ''; targa = ''; costoKm: number | string | null = null; attivo = true;

  ngOnInit() {
    const d = this.dato;
    if (d) Object.assign(this, { nome: d.nome, targa: d.targa ?? '', costoKm: d.costoKm, attivo: d.attivo });
  }

  valido() { return !!this.nome.trim(); }

  salva() {
    return this.esegui(() => this.api.salvaMezzo({
      nome: this.nome.trim(), targa: this.targa.trim() || null, costoKm: numero(this.costoKm), attivo: this.attivo,
    }, this.dato?.id), 'salvato');
  }

  elimina() { return this.esegui(() => this.api.elimina('mezzi', this.dato!.id), 'eliminato'); }
}

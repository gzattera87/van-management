import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton, IonButtons, IonContent, IonHeader, IonInput, IonItem, IonLabel, IonList, IonNote,
  IonSegment, IonSegmentButton, IonText, IonTitle, IonToggle, IonToolbar, ModalController,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import { Attrezzatura, Dipendente, Mezzo, Ruolo, TipoAttivita, TipoCosto } from '../../core/modelli';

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
  imports: [...IMPORT_COMUNI, IonSegment, IonSegmentButton, IonLabel, IonToggle, IonNote],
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
      </ion-list>
      ${erroreTpl}
      @if (dato) {
        <div class="ion-padding">
          <ion-button expand="block" fill="outline" [color]="dato.attivo ? 'danger' : 'primary'" (click)="impostaAttivo()" data-testid="attiva-disattiva">
            {{ dato.attivo ? 'Disattiva' : 'Riattiva' }}
          </ion-button>
        </div>
      }
    </ion-content>`,
})
export class ModaleDipendente extends Modale {
  /** Impostato da ModalController (componentProps). */
  dato?: Dipendente;
  titolo() { return this.dato ? 'Dipendente' : 'Nuovo dipendente'; }
  nome = ''; cognome = ''; email = ''; ruolo: Ruolo = 'Operatore'; registraOre = true;
  costoOrario: number | string | null = null; costoInternoOrario: number | string | null = null;

  ngOnInit() {
    const d = this.dato;
    if (!d) return;
    Object.assign(this, {
      nome: d.nome, cognome: d.cognome, email: d.email, ruolo: d.ruolo, registraOre: d.registraOre,
      costoOrario: d.costoOrario, costoInternoOrario: d.costoInternoOrario,
    });
  }

  valido() {
    return !!this.nome.trim() && !!this.cognome.trim() && /\S+@\S+\.\S+/.test(this.email)
      && (!this.registraOre || numero(this.costoOrario) !== null);
  }

  salva() {
    return this.esegui(() => this.api.salvaDipendente({
      nome: this.nome.trim(), cognome: this.cognome.trim(), email: this.email.trim(), ruolo: this.ruolo,
      registraOre: this.registraOre, costoOrario: numero(this.costoOrario), costoInternoOrario: numero(this.costoInternoOrario),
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

// --- Attrezzatura o materiale ---

@Component({
  selector: 'app-modale-attrezzatura',
  imports: [...IMPORT_COMUNI, IonSegment, IonSegmentButton, IonLabel, IonToggle],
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
            <ion-input label="Unità di misura (pz, sacco, m³, viaggio…)" labelPlacement="floating" maxlength="15"
              [(ngModel)]="unitaMisura" data-testid="campo-unita" />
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
  titolo() { return this.dato ? 'Attrezzatura' : 'Nuova attrezzatura'; }
  nome = ''; tipoCosto: TipoCosto = 'Orario'; unitaMisura = ''; costo: number | string | null = null; attivo = true;

  ngOnInit() {
    const d = this.dato;
    if (d) Object.assign(this, {
      nome: d.nome, tipoCosto: d.tipoCosto, unitaMisura: d.tipoCosto === 'Unitario' ? d.unitaMisura : '',
      costo: d.costo, attivo: d.attivo,
    });
  }

  unita() { return this.tipoCosto === 'Orario' ? 'h' : this.unitaMisura.trim() || 'unità'; }

  valido() {
    return !!this.nome.trim() && numero(this.costo) !== null && (this.tipoCosto === 'Orario' || !!this.unitaMisura.trim());
  }

  salva() {
    return this.esegui(() => this.api.salvaAttrezzatura({
      nome: this.nome.trim(), tipoCosto: this.tipoCosto, costo: numero(this.costo)!,
      unitaMisura: this.tipoCosto === 'Orario' ? 'h' : this.unitaMisura.trim(), attivo: this.attivo,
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

import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AlertController,
  IonButton,
  IonContent,
  IonInput,
  IonItem,
  IonList,
  IonListHeader,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonText,
  IonTextarea,
  ToastController,
  type ViewWillEnter,
} from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataOraIt, numero } from '../../core/formati';
import { LogoAziendaService } from '../../core/logo-azienda.service';
import { FattureService, type NumerazioneFatture } from '../../core/fatture.service';
import { CommesseService, type SpazioFoto } from '../../core/commesse.service';
import type { Impostazioni, StatoBackup } from '../../core/modelli';
import { ridimensionaLogo } from '../../core/ridimensiona-logo';
import { SessioneService } from '../../core/sessione.service';
import { LogoAziendaComponent } from '../shell/logo-azienda.component';
import { ImpostazioniPostaComponent } from './impostazioni-posta.component';

type CampoTesto =
  | 'ragioneSociale'
  | 'partitaIva'
  | 'codiceFiscale'
  | 'iban'
  | 'sedeVia'
  | 'sedeCap'
  | 'sedeComune'
  | 'sedeProvincia'
  | 'telefono'
  | 'email'
  | 'pec';

interface Campo {
  nome: CampoTesto;
  etichetta: string;
  max: number;
  testid: string;
}

/** Campi di testo, nell'ordine in cui compaiono. */
const SEZIONI: { titolo: string; campi: Campo[] }[] = [
  {
    titolo: 'Azienda',
    campi: [
      { nome: 'ragioneSociale', etichetta: 'Ragione sociale', max: 200, testid: 'campo-ragione-sociale' },
      { nome: 'partitaIva', etichetta: 'Partita IVA', max: 11, testid: 'campo-partita-iva' },
      { nome: 'codiceFiscale', etichetta: 'Codice fiscale', max: 16, testid: 'campo-codice-fiscale' },
      { nome: 'iban', etichetta: 'IBAN', max: 42, testid: 'campo-iban' },
    ],
  },
  {
    titolo: 'Sede',
    campi: [
      { nome: 'sedeVia', etichetta: 'Via e civico', max: 150, testid: 'sede-via' },
      { nome: 'sedeCap', etichetta: 'CAP', max: 5, testid: 'sede-cap' },
      { nome: 'sedeComune', etichetta: 'Comune', max: 80, testid: 'sede-comune' },
      { nome: 'sedeProvincia', etichetta: 'Provincia (sigla)', max: 2, testid: 'sede-provincia' },
    ],
  },
  {
    titolo: 'Contatti',
    campi: [
      { nome: 'telefono', etichetta: 'Telefono', max: 30, testid: 'campo-telefono' },
      { nome: 'email', etichetta: 'Email', max: 256, testid: 'campo-email' },
      { nome: 'pec', etichetta: 'PEC', max: 256, testid: 'campo-pec' },
    ],
  },
];

/** Logo, dati dell'azienda nei documenti, parametri generali e stato del backup (solo Amministratore). */
@Component({
  selector: 'app-impostazioni',
  imports: [
    FormsModule,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonInput,
    IonTextarea,
    IonSelect,
    IonSelectOption,
    IonButton,
    IonText,
    IonNote,
    LogoAziendaComponent,
    ImpostazioniPostaComponent,
  ],
  template: ` <ion-content class="ion-padding">
    <h1>Impostazioni</h1>

    @if (spazio(); as sp) {
      <p data-testid="spazio-foto">
        Spazio occupato dalle foto: <strong>{{ megabyte(sp.byte) }}</strong> su {{ megabyte(sp.soglia) }} consigliati.
      </p>
      @if (sp.superata) {
        <ion-text color="danger">
          <p role="alert" data-testid="spazio-foto-avviso">
            Le foto superano la soglia: elimina quelle che non servono più. Le commesse che occupano di più:
            {{ maggiori(sp) }}.
          </p>
        </ion-text>
      }
    }

    @if (backup(); as b) {
      <p data-testid="backup">
        Ultima copia di sicurezza: <strong>{{ ultimaCopia() }}</strong>
      </p>
      @if (b.vecchia) {
        <ion-text color="danger">
          <p role="alert" data-testid="backup-vecchio">
            Il backup non viene eseguito da più di 48 ore: avvisa chi gestisce l'app.
          </p>
        </ion-text>
      }
    }

    @if (azienda.corrente(); as c) {
      <ion-list lines="none" data-testid="sezione-logo">
        <ion-list-header>Logo</ion-list-header>
        <ion-item>
          <app-logo-azienda slot="start" [aziendaId]="c.id" [versione]="c.logoVersione" [nome]="c.ragioneSociale" />
          <ion-note>PNG, JPEG o WebP. Compare nell'intestazione, accanto al nome.</ion-note>
        </ion-item>
      </ion-list>
      <input
        #scegli
        type="file"
        accept="image/png,image/jpeg,image/webp"
        hidden
        (change)="caricaLogo(scegli)"
        data-testid="file-logo"
      />
      @if (erroreLogo()) {
        <ion-text color="danger"
          ><p data-testid="errore-logo">{{ erroreLogo() }}</p></ion-text
        >
      }
      <ion-button fill="outline" (click)="scegli.click()" [disabled]="inCorso()" data-testid="carica-logo">
        Carica logo
      </ion-button>
      @if (c.logoVersione) {
        <ion-button
          fill="clear"
          color="danger"
          (click)="rimuoviLogo()"
          [disabled]="inCorso()"
          data-testid="rimuovi-logo"
        >
          Rimuovi logo
        </ion-button>
      }
    }

    @if (form(); as f) {
      <form (ngSubmit)="salva(f)">
        <ion-list lines="full">
          @for (s of sezioni; track s.titolo) {
            <ion-list-header>{{ s.titolo }}</ion-list-header>
            @for (c of s.campi; track c.nome) {
              <ion-item>
                <ion-input
                  [label]="c.etichetta"
                  labelPlacement="floating"
                  [name]="c.nome"
                  [maxlength]="c.max"
                  [(ngModel)]="f[c.nome]"
                  [attr.data-testid]="c.testid"
                />
              </ion-item>
            }
          }
          <ion-list-header>Documenti e durate</ion-list-header>
          <ion-item>
            <ion-textarea
              label="Note a piè di pagina"
              labelPlacement="floating"
              name="note"
              maxlength="500"
              autoGrow
              [(ngModel)]="f.notePiePagina"
              data-testid="campo-note"
            />
          </ion-item>
          <ion-item>
            <ion-select
              label="Arrotondamento delle durate"
              name="arr"
              interface="popover"
              [(ngModel)]="f.arrotondamentoMinuti"
              data-testid="campo-arrotondamento"
            >
              @for (m of passi; track m) {
                <ion-select-option [value]="m">{{ m }} minuti</ion-select-option>
              }
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Ore di una giornata di lavoro"
              labelPlacement="floating"
              name="oreGiornata"
              type="number"
              inputmode="decimal"
              min="0.5"
              max="24"
              step="0.5"
              [(ngModel)]="f.oreGiornata"
              data-testid="campo-ore-giornata"
            />
          </ion-item>
          <ion-list-header>Pianificazione</ion-list-header>
          <ion-item>
            <ion-input
              label="Posti veicolo in officina (vuoto: nessun controllo)"
              labelPlacement="floating"
              name="postiOfficina"
              type="number"
              inputmode="numeric"
              min="1"
              max="200"
              [(ngModel)]="f.postiOfficina"
              data-testid="campo-posti"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Orario del promemoria ore"
              labelPlacement="stacked"
              name="orarioPromemoria"
              type="time"
              min="08:00"
              max="19:00"
              [(ngModel)]="f.orarioPromemoria"
              data-testid="campo-orario-promemoria"
            />
          </ion-item>
          <ion-list-header>Fattura elettronica</ion-list-header>
          <ion-item>
            <ion-select
              label="Regime fiscale"
              name="regime"
              interface="popover"
              [(ngModel)]="f.regimeFiscale"
              data-testid="campo-regime"
            >
              @for (r of regimi; track r[0]) {
                <ion-select-option [value]="r[0]">{{ r[0] }} · {{ r[1] }}</ion-select-option>
              }
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Ufficio REA (sigla provincia)"
              labelPlacement="floating"
              name="reaUfficio"
              maxlength="2"
              [(ngModel)]="f.reaUfficio"
              data-testid="campo-rea-ufficio"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Numero REA"
              labelPlacement="floating"
              name="reaNumero"
              maxlength="20"
              [(ngModel)]="f.reaNumero"
              data-testid="campo-rea-numero"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Capitale sociale"
              labelPlacement="floating"
              name="capitale"
              type="number"
              inputmode="decimal"
              min="0"
              step="0.01"
              [(ngModel)]="f.capitaleSociale"
              data-testid="campo-capitale"
            />
          </ion-item>
          <ion-item>
            <ion-select
              label="Socio unico"
              name="socioUnico"
              interface="popover"
              [(ngModel)]="f.socioUnico"
              data-testid="campo-socio-unico"
            >
              <ion-select-option [value]="null">Non indicato</ion-select-option>
              <ion-select-option [value]="true">Socio unico</ion-select-option>
              <ion-select-option [value]="false">Più soci</ion-select-option>
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-select
              label="In liquidazione"
              name="liquidazione"
              interface="popover"
              [(ngModel)]="f.inLiquidazione"
              data-testid="campo-liquidazione"
            >
              <ion-select-option [value]="false">No</ion-select-option>
              <ion-select-option [value]="true">Sì</ion-select-option>
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Prefisso del numero fattura"
              labelPlacement="floating"
              name="prefisso"
              maxlength="6"
              [(ngModel)]="f.prefissoFattura"
              data-testid="campo-prefisso"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Giorni di pagamento predefiniti"
              labelPlacement="floating"
              name="giorniPagamento"
              type="number"
              min="0"
              max="365"
              [(ngModel)]="f.giorniPagamento"
              data-testid="campo-giorni-pagamento"
            />
          </ion-item>
        </ion-list>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        <ion-button expand="block" type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
      </form>
    }

    @if (num(); as n) {
      <ion-list lines="full" data-testid="sezione-numerazione">
        <ion-list-header>Numerazione delle fatture {{ n.anno }}</ion-list-header>
        <ion-item>
          <ion-input
            label="Ultimo numero già usato"
            labelPlacement="floating"
            type="number"
            min="0"
            [disabled]="!n.modificabile"
            [(ngModel)]="ultimoNumero"
            name="ultimoNumero"
            data-testid="campo-ultimo-numero"
          />
        </ion-item>
        @if (!n.modificabile) {
          <ion-note>Già emessa una fattura quest'anno: il numero non si cambia più.</ion-note>
        }
      </ion-list>
      @if (erroreNumero()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore-numero">{{ erroreNumero() }}</p></ion-text
        >
      }
      <ion-button
        fill="outline"
        (click)="salvaNumero()"
        [disabled]="inCorso() || !n.modificabile"
        data-testid="salva-numero"
      >
        Salva la numerazione
      </ion-button>
    }
    @if (form()) {
      <app-impostazioni-posta />
    }
    @if (!form() && errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
      >
    }
  </ion-content>`,
})
export class ImpostazioniPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly commesse = inject(CommesseService);
  private readonly fatture = inject(FattureService);
  private readonly sessione = inject(SessioneService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly loghi = inject(LogoAziendaService);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly sezioni = SEZIONI;
  readonly passi = [5, 10, 15, 30];
  readonly regimi: [string, string][] = [
    ['RF01', 'Ordinario'],
    ['RF02', 'Contribuenti minimi'],
    ['RF04', 'Agricoltura e attività connesse'],
    ['RF19', 'Forfettario'],
  ];
  readonly num = signal<NumerazioneFatture | null>(null);
  readonly erroreNumero = signal('');
  ultimoNumero: number | null = null;
  readonly form = signal<Impostazioni | null>(null);
  readonly backup = signal<StatoBackup | null>(null);
  readonly spazio = signal<SpazioFoto | null>(null);

  megabyte(byte: number): string {
    return byte >= 1024 ** 3 ? `${(byte / 1024 ** 3).toFixed(1)} GB` : `${(byte / 1024 ** 2).toFixed(1)} MB`;
  }

  maggiori(sp: SpazioFoto): string {
    return sp.maggiori.map((m) => `${m.numero}/${m.anno} ${m.titolo} (${this.megabyte(m.byte)})`).join(', ');
  }
  readonly ultimaCopia = computed(() => {
    const u = this.backup()?.ultimaCopia;
    return u ? dataOraIt(u) : 'nessuna';
  });
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly erroreLogo = signal('');
  /** Sostituibile nei test: jsdom non decodifica immagini. */
  ridimensiona = ridimensionaLogo;

  ionViewWillEnter() {
    void this.carica();
  }

  async carica() {
    // Con un'altra azienda scelta non devono restare a video i dati della precedente.
    this.form.set(null);
    this.backup.set(null);
    this.spazio.set(null);
    this.errore.set('');
    try {
      this.form.set(await this.api.impostazioni());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
    // Lo stato del backup è informativo: se non si legge, il resto della pagina funziona.
    this.backup.set(await this.api.statoBackup().catch(() => null));
    this.spazio.set(await this.commesse.spazioFoto().catch(() => null));
    this.num.set(null);
    this.erroreNumero.set('');
    const n = await this.fatture.numerazione(new Date().getFullYear()).catch(() => null);
    this.ultimoNumero = n?.ultimoNumero ?? null;
    this.num.set(n);
  }

  async salvaNumero() {
    const n = this.num();
    const v = numero(this.ultimoNumero);
    if (!n) return;
    if (v === null || v < 0 || !Number.isInteger(v)) {
      this.erroreNumero.set('Indica un numero intero, zero se non hai ancora emesso fatture');
      return;
    }
    this.erroreNumero.set('');
    this.inCorso.set(true);
    try {
      this.num.set(await this.fatture.impostaNumerazione(n.anno, v));
      await this.avvisa('Numerazione salvata');
    } catch (e) {
      this.erroreNumero.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async salva(f: Impostazioni) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const dati = { ...f, oreGiornata: numero(f.oreGiornata) ?? 8 };
      // La ragione sociale è obbligatoria; negli altri campi il vuoto vale "non indicato".
      for (const { campi } of SEZIONI)
        for (const { nome } of campi) if (nome !== 'ragioneSociale') dati[nome] = dati[nome]?.trim() || null;
      dati.notePiePagina = dati.notePiePagina?.trim() || null;
      dati.reaUfficio = dati.reaUfficio?.trim() || null;
      dati.reaNumero = dati.reaNumero?.trim() || null;
      dati.prefissoFattura = dati.prefissoFattura?.trim() || null;
      dati.capitaleSociale = numero(dati.capitaleSociale);
      dati.giorniPagamento = numero(dati.giorniPagamento);
      dati.ragioneSociale = dati.ragioneSociale.trim();
      dati.postiOfficina = numero(dati.postiOfficina);
      dati.orarioPromemoria = dati.orarioPromemoria || null;
      this.form.set(await this.api.salvaImpostazioni(dati));
      // Il nome dell'azienda compare nella barra: si rilegge /me se è cambiato.
      if (this.azienda.corrente()?.ragioneSociale !== dati.ragioneSociale) await this.sessione.carica();
      await this.avvisa('Impostazioni salvate');
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async caricaLogo(campo: HTMLInputElement) {
    const file = campo.files?.[0];
    campo.value = ''; // così si può riscegliere lo stesso file
    if (!file) return;
    this.erroreLogo.set('');
    this.inCorso.set(true);
    try {
      let ridotto: Blob;
      try {
        ridotto = await this.ridimensiona(file);
      } catch {
        this.erroreLogo.set('Formati ammessi: PNG, JPEG, WebP');
        return;
      }
      await this.api.caricaLogo(ridotto);
      await this.logoCambiato('Logo caricato');
    } catch (e) {
      this.erroreLogo.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async rimuoviLogo() {
    const a = await this.alert.create({
      header: 'Rimuovere il logo?',
      message: "Nell'intestazione tornerà il logo dell'app.",
      buttons: [
        { text: 'Annulla', role: 'cancel', htmlAttributes: { 'data-testid': 'annulla-rimozione-logo' } },
        { text: 'Rimuovi', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-rimozione-logo' } },
      ],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    this.erroreLogo.set('');
    this.inCorso.set(true);
    try {
      await this.api.rimuoviLogo();
      await this.logoCambiato('Logo rimosso');
    } catch (e) {
      this.erroreLogo.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  /** `/me` riporta la nuova versione: intestazione e anteprima si aggiornano da sole. */
  private async logoCambiato(messaggio: string) {
    await this.loghi.invalida(this.azienda.aziendaId()!);
    // La modifica è già salvata: se il profilo non si rilegge, il logo si aggiornerà alla prossima apertura.
    await this.sessione.carica().catch(() => undefined);
    await this.avvisa(messaggio);
  }

  private async avvisa(message: string) {
    await (await this.toast.create({ message, duration: 2000, position: 'top' })).present();
  }
}

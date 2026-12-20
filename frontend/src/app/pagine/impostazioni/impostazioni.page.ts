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
import { CommesseService, type SpazioFoto } from '../../core/commesse.service';
import type { Impostazioni, StatoBackup } from '../../core/modelli';
import { ridimensionaLogo } from '../../core/ridimensiona-logo';
import { SessioneService } from '../../core/sessione.service';
import { LogoAziendaComponent } from '../shell/logo-azienda.component';

type CampoTesto = Exclude<keyof Impostazioni, 'arrotondamentoMinuti' | 'oreGiornata' | 'fusoOrario'>;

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
        </ion-list>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        <ion-button expand="block" type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
      </form>
    } @else if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
      >
    }
  </ion-content>`,
})
export class ImpostazioniPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly commesse = inject(CommesseService);
  private readonly sessione = inject(SessioneService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly loghi = inject(LogoAziendaService);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly sezioni = SEZIONI;
  readonly passi = [5, 10, 15, 30];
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
      dati.ragioneSociale = dati.ragioneSociale.trim();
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

import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  IonBackButton,
  IonBadge,
  IonButton,
  IonButtons,
  IonCheckbox,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonProgressBar,
  IonSpinner,
  IonText,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircleOutline, cloudOfflineOutline, documentOutline, downloadOutline } from 'ionicons/icons';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { ConnessioneService } from '../../core/connessione.service';
import { messaggioErroreApi } from '../../core/errori';
import type {
  Anagrafica,
  AnteprimaImportazione,
  ElementoAnteprima,
  StatoElemento,
} from '../../core/importazioni.service';
import { ANAGRAFICHE, ImportazioniService, anagraficaValida } from '../../core/importazioni.service';

/** Calcolo delle distanze degli indirizzi importati (solo clienti), guidato a blocchi dall'app. */
export type StatoDistanze =
  | { stato: 'inCorso'; fatte: number; totale: number }
  | { stato: 'fatto'; fatte: number }
  | { stato: 'sedeMancante' }
  | { stato: 'nonDisponibile' }
  | { stato: 'errore'; messaggio: string };

const ETICHETTE: Record<StatoElemento, { testo: string; colore: string }> = {
  Valido: { testo: 'Valido', colore: 'success' },
  Errore: { testo: 'Errore', colore: 'danger' },
  GiaPresente: { testo: 'Già presente', colore: 'medium' },
};

/** Importazione da Excel di un'anagrafica: modello, file, anteprima con scelta degli elementi, esito. */
@Component({
  selector: 'app-importazione',
  imports: [
    RouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonContent,
    IonIcon,
    IonList,
    IonItem,
    IonLabel,
    IonNote,
    IonBadge,
    IonCheckbox,
    IonText,
    IonSpinner,
    IonProgressBar,
  ],
  styles: `
    section {
      margin-bottom: 24px;
    }
    .nascosto {
      display: none;
    }
    .avviso-offline {
      display: flex;
      gap: 8px;
      align-items: center;
      padding: 12px;
      margin-bottom: 16px;
      border-radius: 8px;
      background: var(--ion-color-warning-tint);
    }
    .esito {
      text-align: center;
    }
    .esito > ion-icon {
      font-size: 56px;
    }
    .riepilogo {
      font-weight: 600;
    }
  `,
  template: ` <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/anagrafiche" text="Anagrafiche" /></ion-buttons>
        <ion-title>Importa {{ info()?.titolo ?? '' }}</ion-title>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      @if (!online()) {
        <div class="avviso-offline" role="status" data-testid="avviso-offline">
          <ion-icon name="cloud-offline-outline" aria-hidden="true" />
          L'importazione richiede la connessione.
        </div>
      }

      @if (!anagrafica()) {
        <p>Anagrafica non prevista per l'importazione.</p>
      } @else if (esito(); as e) {
        <div class="esito" role="status" data-testid="esito">
          <ion-icon name="checkmark-circle-outline" color="success" aria-hidden="true" />
          <h2>{{ e.creati }} {{ e.creati === 1 ? info()!.singolare : info()!.plurale }}</h2>

          @if (distanze(); as d) {
            <div data-testid="distanze">
              @switch (d.stato) {
                @case ('inCorso') {
                  <p>Calcolo delle distanze dalla sede: {{ d.fatte }} di {{ d.totale }}</p>
                  <ion-progress-bar [value]="d.totale ? d.fatte / d.totale : 1" />
                }
                @case ('fatto') {
                  <p>Distanze calcolate per {{ d.fatte }} indirizzi.</p>
                }
                @case ('sedeMancante') {
                  <p>
                    <ion-text color="warning"
                      >Le distanze non sono calcolate: imposta l'indirizzo della sede nelle
                      <a routerLink="/impostazioni">Impostazioni</a>.</ion-text
                    >
                  </p>
                }
                @case ('nonDisponibile') {
                  <p>
                    <ion-text color="warning"
                      >Servizio delle distanze non disponibile: riprova dalle
                      <a routerLink="/impostazioni">Impostazioni</a>.</ion-text
                    >
                  </p>
                }
                @case ('errore') {
                  <p>
                    <ion-text color="warning">Calcolo delle distanze interrotto: {{ d.messaggio }}</ion-text>
                  </p>
                }
              }
            </div>
          }

          <ion-button (click)="vaiAllElenco()" data-testid="vai-elenco">Vai all'elenco</ion-button>
          <ion-button fill="outline" (click)="nuovaImportazione()">Importa un altro file</ion-button>
        </div>
      } @else {
        <section>
          <h3>1. Scarica il modello</h3>
          <p>Compila il file con una riga per elemento: il foglio «Istruzioni» spiega formati e campi obbligatori.</p>
          <ion-button
            fill="outline"
            [disabled]="!online() || occupato()"
            (click)="scaricaModello()"
            data-testid="scarica-modello"
          >
            <ion-icon slot="start" name="download-outline" /> Scarica il modello
          </ion-button>
        </section>

        <section>
          <h3>2. Carica il file compilato</h3>
          <p>Solo file .xlsx, fino a 1 MB e 500 righe. Nulla viene registrato finché non confermi.</p>
          <input
            #campo
            type="file"
            class="nascosto"
            data-testid="file"
            accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            (change)="fileScelto($event)"
          />
          <ion-button [disabled]="!online() || occupato()" (click)="campo.click()" data-testid="scegli-file">
            <ion-icon slot="start" name="document-outline" /> Scegli il file
          </ion-button>
          @if (nomeFile(); as nome) {
            <ion-note class="ion-margin-start">{{ nome }}</ion-note>
          }
          @if (occupato()) {
            <ion-spinner name="dots" />
          }
          @if (errore(); as messaggio) {
            <p role="alert" data-testid="errore">
              <ion-text color="danger">{{ messaggio }}</ion-text>
            </p>
          }
        </section>

        @if (anteprima(); as a) {
          <section>
            <h3>3. Controlla e importa</h3>
            <p data-testid="conteggi">
              {{ a.valide }} validi · {{ a.errori }} in errore · {{ a.giaPresenti }} già presenti
            </p>
            @if (a.errori > 0) {
              <p role="alert">
                <ion-text color="danger"
                  >Correggi gli elementi in errore nel file e ricaricalo: l'importazione è possibile solo senza
                  errori.</ion-text
                >
              </p>
            }
            <ion-list>
              @for (e of a.elementi; track e.righe[0]) {
                <ion-item data-testid="elemento">
                  @if (e.stato === 'Valido') {
                    <ion-checkbox
                      slot="start"
                      [checked]="selezionato(e)"
                      (ionChange)="alterna(e, $event.detail.checked)"
                      [attr.aria-label]="'Importa ' + e.descrizione"
                      data-testid="seleziona"
                    />
                  }
                  <ion-label class="ion-text-wrap">
                    <h3>{{ e.descrizione || '—' }}</h3>
                    <p>{{ e.righe.length === 1 ? 'Riga' : 'Righe' }} {{ e.righe.join(', ') }}</p>
                    @for (m of e.errori; track m) {
                      <p>
                        <ion-text color="danger">{{ m }}</ion-text>
                      </p>
                    }
                  </ion-label>
                  <ion-badge slot="end" [color]="etichetta(e).colore" data-testid="stato">{{
                    etichetta(e).testo
                  }}</ion-badge>
                </ion-item>
              }
            </ion-list>
            <p class="riepilogo" data-testid="riepilogo">{{ selezionati().length }} da importare</p>
            <ion-button expand="block" [disabled]="!puoImportare()" (click)="importa()" data-testid="importa"
              >Importa</ion-button
            >
          </section>
        }
      }
    </ion-content>`,
})
export class ImportazionePage {
  private readonly servizio = inject(ImportazioniService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly router = inject(Router);

  readonly online = inject(ConnessioneService).online;
  readonly anagrafica = signal<Anagrafica | null>(null);
  readonly info = computed(() => {
    const a = this.anagrafica();
    return a ? ANAGRAFICHE[a] : null;
  });
  readonly anteprima = signal<AnteprimaImportazione | null>(null);
  readonly nomeFile = signal<string | null>(null);
  readonly esito = signal<{ creati: number } | null>(null);
  readonly distanze = signal<StatoDistanze | null>(null);
  readonly occupato = signal(false);
  readonly errore = signal<string | null>(null);

  /** Elementi scelti, per prima riga del file. */
  private readonly scelte = signal<ReadonlySet<number>>(new Set());
  readonly selezionati = computed(() =>
    (this.anteprima()?.elementi ?? []).filter((e) => e.stato === 'Valido' && this.scelte().has(e.righe[0])),
  );
  /** "Importa": online, nessuna richiesta in corso, nessun errore e almeno un elemento scelto. */
  readonly puoImportare = computed(
    () => this.online() && !this.occupato() && (this.anteprima()?.errori ?? 0) === 0 && this.selezionati().length > 0,
  );

  constructor() {
    addIcons({ checkmarkCircleOutline, cloudOfflineOutline, documentOutline, downloadOutline });
    const a = inject(ActivatedRoute).snapshot.paramMap.get('anagrafica');
    this.anagrafica.set(anagraficaValida(a) ? a : null);
  }

  etichetta(e: ElementoAnteprima): { testo: string; colore: string } {
    return ETICHETTE[e.stato];
  }
  selezionato(e: ElementoAnteprima): boolean {
    return this.scelte().has(e.righe[0]);
  }

  alterna(e: ElementoAnteprima, scelto: boolean): void {
    const nuove = new Set(this.scelte());
    if (scelto) nuove.add(e.righe[0]);
    else nuove.delete(e.righe[0]);
    this.scelte.set(nuove);
  }

  async scaricaModello(): Promise<void> {
    await this.esegui((a) => this.servizio.scaricaModello(a));
  }

  async fileScelto(ev: Event): Promise<void> {
    const campo = ev.target as HTMLInputElement;
    const file = campo.files?.[0];
    campo.value = '';
    if (file) await this.carica(file);
  }

  async carica(file: File): Promise<void> {
    this.anteprima.set(null);
    this.nomeFile.set(file.name);
    await this.esegui(async (a) => {
      const anteprima = await this.servizio.anteprima(a, file);
      this.anteprima.set(anteprima);
      // I validi arrivano tutti scelti; i già presenti non si possono scegliere.
      this.scelte.set(new Set(anteprima.elementi.filter((e) => e.stato === 'Valido').map((e) => e.righe[0])));
    });
  }

  async importa(): Promise<void> {
    if (!this.puoImportare()) return;
    const elementi = this.selezionati().map((e) => e.dati);
    await this.esegui(async (a) => {
      this.esito.set(await this.servizio.conferma(a, elementi));
      this.anteprima.set(null);
    });
    if (this.esito() && this.anagrafica() === 'clienti') await this.calcolaDistanze();
  }

  /** Gli indirizzi importati sono "da calcolare": li si calcola a blocchi, come il ricalcolo delle Impostazioni. */
  async calcolaDistanze(): Promise<void> {
    let fatte = 0;
    this.distanze.set({ stato: 'inCorso', fatte, totale: 0 });
    try {
      for (;;) {
        const r = await this.anagrafiche.ricalcolaDistanze(20);
        fatte += r.elaborati;
        this.distanze.set({ stato: 'inCorso', fatte, totale: fatte + r.rimanenti });
        if (r.rimanenti === 0 || r.elaborati === 0) break;
      }
      this.distanze.set({ stato: 'fatto', fatte });
    } catch (e) {
      const status = e instanceof HttpErrorResponse ? e.status : 0;
      this.distanze.set(
        status === 409
          ? { stato: 'sedeMancante' }
          : status === 503
            ? { stato: 'nonDisponibile' }
            : { stato: 'errore', messaggio: messaggioErroreApi(e) },
      );
    }
  }

  vaiAllElenco(): void {
    void this.router.navigateByUrl('/anagrafiche');
  }

  nuovaImportazione(): void {
    this.esito.set(null);
    this.distanze.set(null);
    this.anteprima.set(null);
    this.nomeFile.set(null);
    this.errore.set(null);
  }

  private async esegui(azione: (a: Anagrafica) => Promise<unknown>) {
    const a = this.anagrafica();
    if (!a || this.occupato() || !this.online()) return;
    this.occupato.set(true);
    this.errore.set(null);
    try {
      await azione(a);
    } catch (e) {
      this.errore.set(
        e instanceof HttpErrorResponse && e.status === 413 ? 'Il file supera 1 MB.' : messaggioErroreApi(e),
      );
    } finally {
      this.occupato.set(false);
    }
  }
}

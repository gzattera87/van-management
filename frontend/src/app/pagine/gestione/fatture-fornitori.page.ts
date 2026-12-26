import { Component, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AlertController, IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt, dataOraIt, euro, numero } from '../../core/formati';
import {
  ScadenzarioService,
  type ElencoFattureFornitore,
  type FatturaFornitoreElenco,
} from '../../core/scadenzario.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';

import { ImportaFattureComponent } from './importa-fatture.component';

const DIMENSIONE = 50;

/** Fatture ricevute: importazione dai file del portale, inserimento a mano, elenco. */
@Component({
  selector: 'app-fatture-fornitori',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText, CampoRicercaComponent, ImportaFattureComponent],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/scadenzario">← Scadenzario</a>
      <h1>Fatture dei fornitori</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      <app-importa-fatture (importate)="carica()" />

      <h2>Inserimento a mano</h2>
      <ion-button size="small" fill="outline" (click)="aMano.set(!aMano())" data-testid="a-mano"
        >Nuova fattura senza file</ion-button
      >
      @if (aMano()) {
        <form class="riga" (ngSubmit)="crea()">
          <app-campo-ricerca
            etichetta="Fornitore"
            [cerca]="cercaFornitore"
            [ngModel]="fornitore()"
            name="fornitore"
            (scelta)="fornitore.set($event)"
            data-testid="fornitore"
          />
          <label>
            Documento
            <select name="tipo" [(ngModel)]="form.tipoDocumento">
              <option value="TD01">Fattura</option>
              <option value="TD04">Nota di credito</option>
            </select>
          </label>
          <label>Numero <input name="numero" maxlength="20" [(ngModel)]="form.numero" data-testid="numero" /></label>
          <label>Data <input type="date" name="data" [(ngModel)]="form.data" data-testid="data" /></label>
          <label
            >Imponibile
            <input name="imponibile" inputmode="decimal" [(ngModel)]="form.imponibile" data-testid="imponibile" />
          </label>
          <label>IVA <input name="iva" inputmode="decimal" [(ngModel)]="form.iva" data-testid="iva" /></label>
          @for (s of rate; track $index; let i = $index) {
            <label>
              Scadenza {{ i + 1 }}
              <input type="date" [name]="'rata-data-' + i" [(ngModel)]="s.data" />
            </label>
            <label>
              Importo {{ i + 1 }}
              <input inputmode="decimal" [name]="'rata-importo-' + i" [(ngModel)]="s.importo" />
            </label>
          }
          <ion-button type="button" size="small" fill="clear" (click)="aggiungiRata()">Aggiungi scadenza</ion-button>
          <ion-button type="submit" size="small" data-testid="salva">Salva</ion-button>
        </form>
        <p>
          <small
            >Senza scadenze valgono quelle della condizione di pagamento del fornitore; se non ne ha, una sola alla data
            della fattura.</small
          >
        </p>
      }

      <h2>Registrate</h2>
      @if (dati(); as d) {
        @if (d.ultimaImportazione) {
          <p data-testid="ultima-importazione">Ultima importazione: {{ dataOra(d.ultimaImportazione) }}</p>
        }
        <label class="cerca">Cerca <input type="search" [(ngModel)]="q" (change)="vai(1)" data-testid="cerca" /></label>
        @if (d.elementi.length) {
          <table>
            <thead>
              <tr>
                <th>Fornitore</th>
                <th>Numero</th>
                <th>Data</th>
                <th class="num">Totale</th>
                <th class="num">Da pagare</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (f of d.elementi; track f.id) {
                <tr data-testid="fattura-fornitore">
                  <td>
                    <a [routerLink]="['/gestione/soggetti', f.fornitoreId]">{{ f.fornitore }}</a>
                  </td>
                  <td>{{ f.numero }}{{ f.tipoDocumento === 'TD04' ? ' (nota di credito)' : '' }}</td>
                  <td>{{ giorno(f.data) }}</td>
                  <td class="num">{{ euro(f.totale) }}</td>
                  <td class="num">{{ euro(f.residuo) }}</td>
                  <td>
                    <ion-button size="small" fill="clear" color="danger" (click)="elimina(f)" data-testid="elimina"
                      >Elimina</ion-button
                    >
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <nav class="riga" aria-label="Pagine">
            <ion-button fill="clear" [disabled]="pagina() <= 1" (click)="vai(pagina() - 1)">Precedente</ion-button>
            <span>{{ d.totale }} in tutto</span>
            <ion-button fill="clear" [disabled]="pagina() * dimensione >= d.totale" (click)="vai(pagina() + 1)"
              >Successiva</ion-button
            >
          </nav>
        } @else {
          <p>Nessuna fattura.</p>
        }
      }
    </ion-content>
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 8px 16px;
      margin-top: 8px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .cerca {
      max-width: 280px;
    }
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: start;
      padding: 6px 8px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      overflow-wrap: anywhere;
    }
    .num {
      text-align: end;
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class FattureFornitoriPage implements OnInit, ViewWillEnter {
  private readonly api = inject(ScadenzarioService);
  private readonly soggetti = inject(SoggettiService);
  private readonly avvisi = inject(AlertController);

  readonly dati = signal<ElencoFattureFornitore | null>(null);
  readonly pagina = signal(1);
  readonly dimensione = DIMENSIONE;
  readonly aMano = signal(false);
  readonly fornitore = signal<Voce | null>(null);
  readonly errore = signal('');
  readonly euro = euro;
  readonly giorno = dataIt;
  readonly dataOra = dataOraIt;

  /** Il riepilogo dei collaboratori apre la pagina già filtrata sul fornitore. */
  q = inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '';
  form = this.formVuoto();
  rate: { data: string; importo: string }[] = [];

  readonly cercaFornitore = async (q: string): Promise<Voce[]> =>
    (await this.soggetti.cercaFornitori(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  ngOnInit(): void {
    void this.carica();
  }
  ionViewWillEnter(): void {
    void this.carica();
  }

  vai(pagina: number): void {
    this.pagina.set(pagina);
    void this.carica();
  }

  async carica(): Promise<void> {
    try {
      this.dati.set(await this.api.fatture(this.q, this.pagina()));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  aggiungiRata(): void {
    this.rate.push({ data: '', importo: '' });
  }

  async crea(): Promise<void> {
    const fornitore = this.fornitore();
    const imponibile = numero(this.form.imponibile);
    if (!fornitore || !this.form.numero.trim() || !this.form.data || imponibile === null) {
      this.errore.set('Indica fornitore, numero, data e imponibile');
      return;
    }
    this.errore.set('');
    try {
      await this.api.creaFattura({
        fornitoreId: fornitore.id,
        numero: this.form.numero,
        data: this.form.data,
        imponibile,
        iva: numero(this.form.iva) ?? 0,
        tipoDocumento: this.form.tipoDocumento,
        ordineId: null,
        scadenze: this.rate.length ? this.rate.map((r) => ({ data: r.data, importo: numero(r.importo) ?? 0 })) : null,
      });
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return;
    }
    this.form = this.formVuoto();
    this.rate = [];
    this.fornitore.set(null);
    this.aMano.set(false);
    await this.carica();
  }

  async elimina(f: FatturaFornitoreElenco): Promise<void> {
    const avviso = await this.avvisi.create({
      header: `Eliminare la fattura ${f.numero}?`,
      message: 'Spariscono anche le sue scadenze.',
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Elimina', role: 'destructive' },
      ],
    });
    await avviso.present();
    if ((await avviso.onDidDismiss()).role !== 'destructive') return;
    this.errore.set('');
    try {
      await this.api.eliminaFattura(f.id);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return;
    }
    await this.carica();
  }

  private formVuoto() {
    return { tipoDocumento: 'TD01', numero: '', data: '', imponibile: '', iva: '' };
  }
}

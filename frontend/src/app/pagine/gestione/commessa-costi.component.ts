import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import {
  ConsuntivoService,
  ETICHETTA_TIPO_COSTO,
  type CostoEsterno,
  type DatiCosto,
  type TipoCosto,
} from '../../core/consuntivo.service';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { Scheda } from '../../shared/scheda';

const VUOTO = (): DatiCosto => ({
  tipo: 'LavorazioneEsterna',
  descrizione: '',
  data: oggiIso(),
  importo: null,
  fornitoreId: null,
  riferimento: null,
});

/** Lavorazioni di terzi, acquisti diretti e altri costi della commessa, IVA esclusa. */
@Component({
  selector: 'app-commessa-costi',
  imports: [FormsModule, IonButton, IonText, CampoRicercaComponent],
  template: `
    <h2>Costi esterni</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-costi">{{ errore() }}</p></ion-text
      >
    }
    @if (costi().length) {
      <table>
        <thead>
          <tr>
            <th scope="col">Data</th>
            <th scope="col">Descrizione</th>
            <th scope="col">Fornitore</th>
            <th scope="col" class="num">Imponibile</th>
            <th scope="col"></th>
          </tr>
        </thead>
        <tbody>
          @for (c of costi(); track c.id) {
            <tr data-testid="costo">
              <td>{{ dataIt(c.data) }}</td>
              <td>
                {{ c.descrizione }} <small>{{ tipi[c.tipo] }}{{ c.riferimento ? ' · ' + c.riferimento : '' }}</small>
              </td>
              <td>{{ c.fornitore ?? '' }}</td>
              <td class="num">{{ euro(c.importo) }}</td>
              <td>
                @if (!bloccato()) {
                  <ion-button fill="clear" size="small" (click)="modifica(c)" data-testid="costo-modifica"
                    >Modifica</ion-button
                  >
                  <ion-button
                    fill="clear"
                    size="small"
                    color="danger"
                    [disabled]="inCorso()"
                    (click)="elimina(c)"
                    data-testid="costo-elimina"
                    >Elimina</ion-button
                  >
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    } @else {
      <p>Nessun costo esterno.</p>
    }

    @if (bloccato()) {
      <p>Il consuntivo è chiuso: i costi non si modificano.</p>
    } @else if (form(); as f) {
      <form (ngSubmit)="salva()" data-testid="costo-form">
        <label>
          Tipo
          <select name="tipo" [(ngModel)]="f.tipo" data-testid="costo-tipo">
            @for (t of elencoTipi; track t[0]) {
              <option [ngValue]="t[0]">{{ t[1] }}</option>
            }
          </select>
        </label>
        <label class="largo">
          Descrizione
          <input name="descrizione" maxlength="200" [(ngModel)]="f.descrizione" data-testid="costo-descrizione" />
        </label>
        <label>
          Data
          <input type="date" name="data" [(ngModel)]="f.data" data-testid="costo-data" />
        </label>
        <label>
          Imponibile (IVA esclusa)
          <input name="importo" inputmode="decimal" [(ngModel)]="importo" data-testid="costo-importo" />
        </label>
        <label>
          Riferimento (fattura, DDT)
          <input name="riferimento" maxlength="60" [(ngModel)]="f.riferimento" />
        </label>
        <div class="largo">
          @if (f.fornitoreId) {
            <span>Fornitore: {{ fornitore() }}</span>
            <ion-button fill="clear" size="small" (click)="scegli(null)">Cambia</ion-button>
          } @else {
            <app-campo-ricerca etichetta="Fornitore (facoltativo)" [cerca]="cerca" (scelta)="scegli($event)" />
          }
        </div>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="costo-salva">Salva il costo</ion-button>
        <ion-button fill="clear" (click)="form.set(null)">Annulla</ion-button>
      </form>
    } @else {
      <ion-button fill="outline" (click)="nuovo()" data-testid="costo-nuovo">Aggiungi un costo</ion-button>
    }
  `,
  styles: `
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      text-align: left;
    }
    .num {
      text-align: right;
    }
    form {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
      gap: 12px;
      max-width: 900px;
    }
    .largo {
      grid-column: 1 / -1;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
  `,
})
export class CommessaCostiComponent extends Scheda {
  private readonly api = inject(ConsuntivoService);
  private readonly soggetti = inject(SoggettiService);

  readonly commessaId = input.required<number>();
  /** Consuntivo chiuso. */
  readonly bloccato = input(false);
  readonly cambiati = output<void>();

  readonly costi = signal<CostoEsterno[]>([]);
  readonly form = signal<DatiCosto | null>(null);
  readonly fornitore = signal('');
  readonly tipi = ETICHETTA_TIPO_COSTO;
  readonly elencoTipi = Object.entries(ETICHETTA_TIPO_COSTO) as [TipoCosto, string][];
  readonly euro = euro;
  readonly dataIt = dataIt;
  importo = '';
  private id: number | null = null;

  readonly cerca = async (q: string): Promise<Voce[]> =>
    (await this.soggetti.cercaFornitori(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  constructor() {
    super();
    effect(() => void this.carica(this.commessaId()));
  }

  private async carica(id: number): Promise<void> {
    await this.esegui(async () => this.costi.set(await this.api.costi(id)));
  }

  nuovo(): void {
    this.id = null;
    this.importo = '';
    this.fornitore.set('');
    this.form.set(VUOTO());
  }

  modifica(c: CostoEsterno): void {
    this.id = c.id;
    this.importo = String(c.importo);
    this.fornitore.set(c.fornitore ?? '');
    this.form.set({
      tipo: c.tipo,
      descrizione: c.descrizione,
      data: c.data,
      importo: c.importo,
      fornitoreId: c.fornitoreId,
      riferimento: c.riferimento,
    });
  }

  scegli(v: Voce | null): void {
    this.fornitore.set(v?.etichetta ?? '');
    this.form.update((f) => f && { ...f, fornitoreId: v?.id ?? null });
  }

  async salva(): Promise<void> {
    const f = this.form()!;
    const importo = numero(this.importo);
    if (!f.descrizione.trim() || importo === null || importo <= 0 || !f.data) {
      this.errore.set('Indica descrizione, data e importo');
      return;
    }
    const ok = await this.esegui(async () => {
      await this.api.salvaCosto(this.commessaId(), { ...f, importo }, this.id);
      this.costi.set(await this.api.costi(this.commessaId()));
    });
    if (ok) {
      this.form.set(null);
      this.cambiati.emit();
    }
  }

  async elimina(c: CostoEsterno): Promise<void> {
    if (!(await this.conferma('Eliminare il costo?'))) return;
    const ok = await this.esegui(async () => {
      await this.api.eliminaCosto(this.commessaId(), c.id);
      this.costi.set(await this.api.costi(this.commessaId()));
    });
    if (ok) this.cambiati.emit();
  }
}

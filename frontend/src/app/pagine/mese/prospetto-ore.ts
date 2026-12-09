import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { addIcons } from 'ionicons';
import { downloadOutline } from 'ionicons/icons';
import { IonButton, IonIcon, IonNote, IonText, ToastController } from '@ionic/angular';
import { COLORI_ASSENZA, oreDecimali, ProspettoOreService, SIGLE_ASSENZA } from '../../core/assenze.service';
import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { daIso } from '../../core/formati';
import { ProspettoOre, TipoAssenza, TotaliOre } from '../../core/modelli';

/** Tipi sempre in colonna nei totali; Infortunio e Altro solo se presenti nel mese. */
const TIPI_FISSI: TipoAssenza[] = ['Ferie', 'Permesso', 'Malattia', 'Maltempo'];
const formatoGiornoSettimana = new Intl.DateTimeFormat('it-IT', { weekday: 'narrow' });

/**
 * Tab "Ore" della scheda Mese: griglia dipendenti × giorni con ore lavorate e assenze per tipo, totali per riga e per
 * colonna, ed export Excel per il consulente del lavoro. Solo ore, nessun importo.
 */
@Component({
  selector: 'app-prospetto-ore',
  imports: [IonButton, IonIcon, IonNote, IonText],
  styles: `
    :host { display: block; padding: 8px 0; }
    .scroll { overflow-x: auto; margin: 0 8px; border: 1px solid var(--ion-color-step-150, #ddd); border-radius: 8px; }
    table { border-collapse: separate; border-spacing: 0; font-size: 0.75rem; min-width: 100%; }
    th, td { padding: 4px 6px; text-align: center; white-space: nowrap; border-bottom: 1px solid var(--ion-color-step-100, #eee); }
    th { font-weight: 600; background: var(--ion-background-color, #fff); }
    .fissa { position: sticky; left: 0; z-index: 1; text-align: left; background: var(--ion-background-color, #fff);
      border-right: 1px solid var(--ion-color-step-150, #ddd); min-width: 110px; }
    .festivo { background: var(--ion-color-step-50, #f4f5f8); color: var(--ion-color-medium); }
    .totale { font-weight: 600; border-left: 1px solid var(--ion-color-step-150, #ddd); }
    tfoot td { font-weight: 600; border-top: 2px solid var(--ion-color-step-200, #ccc); }
    .assenza { display: block; font-weight: 600; }
    .azioni { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 4px; padding: 0 12px 8px; }
    .legenda { padding: 8px 12px; font-size: 0.75rem; }
  `,
  template: `
    <div class="azioni">
      <ion-note>Ore in centesimi (1,5 = 1 h 30). Giornata intera di assenza = {{ oreGiornata() }} h.</ion-note>
      <ion-button fill="outline" (click)="esporta()" [disabled]="!prospetto()" data-testid="esporta-paghe">
        <ion-icon slot="start" name="download-outline" />Esporta per le paghe
      </ion-button>
    </div>
    @if (errore()) { <ion-text color="danger"><p class="ion-padding-horizontal">{{ errore() }}</p></ion-text> }
    @if (prospetto(); as p) {
      <div class="scroll" data-testid="prospetto-ore">
        <table>
          <thead>
            <tr>
              <th class="fissa">Dipendente</th>
              @for (g of p.giorni; track g.data) {
                <th [class.festivo]="!g.lavorativo">{{ giorno(g.data) }}<br />{{ settimana(g.data) }}</th>
              }
              <th class="totale">Lavorate</th>
              @for (t of tipiColonna(); track t) { <th class="totale" [style.color]="colori[t]">{{ t }}</th> }
              <th class="totale">Totale</th>
            </tr>
          </thead>
          <tbody>
            @for (d of p.dipendenti; track d.id) {
              <tr data-testid="riga-prospetto">
                <td class="fissa">{{ d.nome }}</td>
                @for (c of d.celle; track c.data; let n = $index) {
                  <td [class.festivo]="!p.giorni[n].lavorativo">
                    {{ ore(c.minutiLavorati) }}
                    @for (a of c.assenze; track a.tipo) {
                      <span class="assenza" [style.color]="colori[a.tipo]" [title]="a.tipo">{{ sigle[a.tipo] }} {{ ore(a.minuti) }}</span>
                    }
                  </td>
                }
                <td class="totale">{{ ore(d.totali.minutiLavorati) }}</td>
                @for (t of tipiColonna(); track t) { <td class="totale">{{ ore(minutiTipo(d.totali, t)) }}</td> }
                <td class="totale" data-testid="totale-dipendente">{{ ore(d.totali.minutiTotali) }}</td>
              </tr>
            } @empty {
              <tr><td class="fissa" [attr.colspan]="p.giorni.length + 3">Nessun dipendente registra ore</td></tr>
            }
          </tbody>
          <tfoot>
            <tr>
              <td class="fissa">Totale</td>
              @for (t of p.totaliGiorni; track $index; let n = $index) {
                <td [class.festivo]="!p.giorni[n].lavorativo">{{ ore(t.minutiTotali) }}</td>
              }
              <td class="totale" data-testid="totale-lavorate">{{ ore(p.totali.minutiLavorati) }}</td>
              @for (t of tipiColonna(); track t) { <td class="totale">{{ ore(minutiTipo(p.totali, t)) }}</td> }
              <td class="totale" data-testid="totale-mese-ore">{{ ore(p.totali.minutiTotali) }}</td>
            </tr>
          </tfoot>
        </table>
      </div>
      <div class="legenda">
        @for (t of tipiColonna(); track t) { <span [style.color]="colori[t]">{{ sigle[t] }} = {{ t }} </span> }
      </div>
    }`,
})
export class ProspettoOreComponent {
  private readonly api = inject(ProspettoOreService);
  private readonly toast = inject(ToastController);

  readonly anno = input.required<number>();
  readonly mese = input.required<number>();

  readonly colori = COLORI_ASSENZA;
  readonly sigle = SIGLE_ASSENZA;
  readonly ore = oreDecimali;
  readonly prospetto = signal<ProspettoOre | null>(null);
  readonly errore = signal('');
  readonly oreGiornata = computed(() => (this.prospetto()?.oreGiornata ?? 8).toLocaleString('it-IT'));
  readonly tipiColonna = computed<TipoAssenza[]>(() => {
    const t = this.prospetto()?.totali;
    const extra: TipoAssenza[] = (['Infortunio', 'Altro'] as TipoAssenza[]).filter((x) => t && this.minutiTipo(t, x) > 0);
    return [...TIPI_FISSI, ...extra];
  });

  constructor() {
    addIcons({ downloadOutline });
    effect(() => { void this.carica(this.anno(), this.mese()); });
  }

  giorno(data: string) { return String(daIso(data).getDate()); }
  settimana(data: string) { return formatoGiornoSettimana.format(daIso(data)); }
  minutiTipo(t: TotaliOre, tipo: TipoAssenza) { return t.assenze.find((a) => a.tipo === tipo)?.minuti ?? 0; }

  private async carica(anno: number, mese: number) {
    this.errore.set('');
    try {
      const p = await this.api.leggi(anno, mese);
      if (anno === this.anno() && mese === this.mese()) this.prospetto.set(p);
    } catch (e) {
      this.prospetto.set(null);
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async esporta() {
    try {
      scaricaFile(await this.api.excel(this.anno(), this.mese()));
    } catch (e) {
      const t = await this.toast.create({ message: messaggioErroreApi(e), duration: 3000, color: 'danger' });
      await t.present();
    }
  }
}

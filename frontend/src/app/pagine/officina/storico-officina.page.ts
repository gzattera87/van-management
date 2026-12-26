import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonContent, IonText, ToastController, type ViewWillEnter } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { ConnessioneService } from '../../core/connessione.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, oggiIso } from '../../core/formati';
import {
  ETICHETTA_ASSENZA,
  ETICHETTA_INDISPONIBILE,
  OreService,
  etichettaCommessaOre,
  formatoMinuti,
  type Assenza,
  type OreRegistrata,
  type TipoAssenza,
} from '../../core/ore.service';
import { GIORNI_LOCALI, SincronizzazioneService, giorniFa } from '../../core/sincronizzazione.service';

interface Giorno {
  data: string;
  minuti: number;
  righe: OreRegistrata[];
}

/** Scheda "Storico": le proprie ore delle ultime 4 settimane (anche senza rete) e le assenze. */
@Component({
  selector: 'app-storico-officina',
  imports: [FormsModule, IonContent, IonButton, IonText],
  styles: `
    .riga {
      display: flex;
      justify-content: space-between;
      gap: 8px;
      padding: 6px 0;
      border-bottom: 1px solid var(--ion-color-light-shade);
    }
    label {
      display: block;
      margin-top: 8px;
      font-weight: 600;
    }
    select,
    input {
      width: 100%;
      min-height: 40px;
      font: inherit;
      padding: 4px 6px;
      box-sizing: border-box;
    }
  `,
  template: `
    <ion-content class="ion-padding">
      <h1>Storico</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      <h2>Ore delle ultime 4 settimane</h2>
      @for (g of giorni(); track g.data) {
        <div data-testid="giorno-storico">
          <strong>{{ data(g.data) }} · {{ formato(g.minuti) }}</strong>
          @for (r of g.righe; track r.id) {
            <div class="riga" data-testid="ore-storico">
              <span>
                {{ titolo(r) }}
                @if (r.faseDescrizione) {
                  · {{ r.faseDescrizione }}
                }
                @if (r.note) {
                  <br /><small>{{ r.note }}</small>
                }
              </span>
              <span>
                {{ formato(r.minuti) }}
                <ion-button size="small" fill="clear" color="danger" [disabled]="!connessione.online()" (click)="eliminaOre(r)"
                  >Elimina</ion-button
                >
              </span>
            </div>
          }
        </div>
      }
      @if (!giorni().length) {
        <p data-testid="nessuna-ora">Nessuna ora registrata nelle ultime 4 settimane.</p>
      }

      <h2 data-testid="titolo-assenze">{{ collaboratore() ? 'Indisponibilità' : 'Assenze' }}</h2>
      @if (!connessione.online()) {
        <p>{{ collaboratore() ? 'Le indisponibilità' : 'Le assenze' }} si gestiscono con la rete.</p>
      } @else {
        @for (a of assenze(); track a.id) {
          <div class="riga" data-testid="assenza">
            <span
              >{{ data(a.data) }} · {{ collaboratore() ? indisponibile : tipi[a.tipo] }} · {{ a.giornataIntera ? 'giornata intera' : formato(a.minuti ?? 0) }}</span
            >
            <ion-button size="small" fill="clear" color="danger" (click)="eliminaAssenza(a)">Elimina</ion-button>
          </div>
        }
        @if (!assenze().length) {
          <p>{{ collaboratore() ? 'Nessuna indisponibilità registrata.' : 'Nessuna assenza registrata.' }}</p>
        }
        <h3>{{ collaboratore() ? 'Nuova indisponibilità' : 'Nuova assenza' }}</h3>
        @if (!collaboratore()) {
          <label for="tipo">Tipo</label>
          <select id="tipo" [(ngModel)]="tipo" data-testid="assenza-tipo">
            @for (t of elencoTipi; track t) {
              <option [value]="t">{{ tipi[t] }}</option>
            }
          </select>
        }
        <label for="dal">Dal</label>
        <input id="dal" type="date" [(ngModel)]="dal" data-testid="assenza-dal" />
        <label for="al">Al (facoltativo)</label>
        <input id="al" type="date" [(ngModel)]="al" data-testid="assenza-al" />
        <label><input type="checkbox" [(ngModel)]="intera" data-testid="assenza-intera" style="width:auto;min-height:0" /> Giornata intera</label>
        @if (!intera) {
          <label for="ore">{{ collaboratore() ? 'Ore di indisponibilità' : 'Ore di assenza' }}</label>
          <input id="ore" inputmode="decimal" [(ngModel)]="ore" data-testid="assenza-ore" />
        }
        <ion-button class="ion-margin-top" (click)="creaAssenza()" data-testid="assenza-salva">{{
          collaboratore() ? 'Registra indisponibilità' : 'Registra assenza'
        }}</ion-button>
      }
    </ion-content>
  `,
})
export class StoricoOfficinaPage implements ViewWillEnter {
  private readonly api = inject(OreService);
  private readonly sync = inject(SincronizzazioneService);
  private readonly toast = inject(ToastController);
  private readonly azienda = inject(AziendaCorrenteService);
  readonly connessione = inject(ConnessioneService);

  readonly giorni = signal<Giorno[]>([]);
  readonly assenze = signal<Assenza[]>([]);
  readonly errore = signal('');
  readonly formato = formatoMinuti;
  readonly data = dataIt;
  readonly titolo = etichettaCommessaOre;
  /** Un collaboratore non ha ferie, permessi o malattia: dice solo quando non c'è. */
  readonly collaboratore = computed(() => !!this.azienda.corrente()?.collaboratore);
  readonly indisponibile = ETICHETTA_INDISPONIBILE;
  readonly tipi = ETICHETTA_ASSENZA;
  readonly elencoTipi = Object.keys(ETICHETTA_ASSENZA) as TipoAssenza[];

  tipo: TipoAssenza = 'Ferie';
  dal = oggiIso();
  al = '';
  intera = true;
  ore = '';

  async ionViewWillEnter(): Promise<void> {
    this.errore.set('');
    await this.leggiOre();
    if (this.connessione.online()) await this.leggiAssenze();
  }

  async eliminaOre(r: OreRegistrata): Promise<void> {
    try {
      await this.api.elimina(r.id);
      await this.leggiOre(true);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async eliminaAssenza(a: Assenza): Promise<void> {
    try {
      await this.api.eliminaAssenza(a.id);
      await this.leggiAssenze();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async creaAssenza(): Promise<void> {
    this.errore.set('');
    const minuti = this.intera ? null : Math.round(Number(this.ore.replace(',', '.')) * 60);
    if (!this.intera && !(minuti && minuti > 0)) return void this.errore.set(`Indica le ore di ${this.collaboratore() ? 'indisponibilità' : 'assenza'}`);
    try {
      await this.api.creaAssenza({
        dal: this.dal,
        al: this.al || null,
        tipo: this.collaboratore() ? 'Altro' : this.tipo,
        giornataIntera: this.intera,
        minuti,
        note: null,
      });
      await (await this.toast.create({ message: this.collaboratore() ? 'Indisponibilità registrata' : 'Assenza registrata', duration: 2500, color: 'success', position: 'top' })).present();
      await this.leggiAssenze();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private async leggiOre(dalServer = false): Promise<void> {
    const dal = giorniFa(GIORNI_LOCALI - 1);
    const al = oggiIso();
    let righe: OreRegistrata[];
    if (dalServer || this.connessione.online()) {
      try {
        righe = await this.api.ore(dal, al);
        await this.sync.salvaOre(dal, al, righe);
      } catch {
        righe = await this.sync.oreLocali(dal, al);
      }
    } else {
      righe = await this.sync.oreLocali(dal, al);
    }
    const perGiorno = new Map<string, OreRegistrata[]>();
    for (const r of righe) perGiorno.set(r.data, [...(perGiorno.get(r.data) ?? []), r]);
    this.giorni.set(
      [...perGiorno.entries()]
        .sort(([a], [b]) => b.localeCompare(a))
        .map(([data, rr]) => ({ data, righe: rr, minuti: rr.reduce((s, r) => s + r.minuti, 0) })),
    );
  }

  private async leggiAssenze(): Promise<void> {
    try {
      this.assenze.set(await this.api.assenze(giorniFa(15), giorniFa(-44)));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}

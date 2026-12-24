import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import {
  AcquistiService,
  oltreOrdinato,
  type ArrivoInput,
  type Ordine,
  type PrezzoDaAggiornare,
} from '../../core/acquisti.service';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

interface RigaDaRicevere {
  rigaOrdineId: number;
  descrizione: string;
  unita: string | null;
  quantita: string;
  costo: string;
  costoProposto: number;
}

/** Registrazione degli arrivi (con le quantità che mancano già scritte), storico e proposte di prezzo. */
@Component({
  selector: 'app-ordine-arrivi',
  imports: [FormsModule, IonButton, IonText],
  template: `
    <h2>Arrivi</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-arrivi">{{ errore() }}</p></ion-text
      >
    }

    @for (p of prezzi(); track p.articoloId) {
      <p class="proposta" data-testid="proposta-prezzo">
        {{ p.codice }} · {{ p.descrizione }}: arrivato a <strong>{{ euro(p.prezzoNuovo) }}</strong>, il prezzo del
        fornitore è {{ euro(p.prezzoAttuale) }}.
        <ion-button size="small" [disabled]="inCorso()" (click)="aggiornaPrezzo(p)" data-testid="aggiorna-prezzo"
          >Aggiorna il prezzo</ion-button
        >
        <ion-button size="small" fill="clear" (click)="scarta(p)">Lascia com'è</ion-button>
      </p>
    }

    @if (form(); as righe) {
      <form (ngSubmit)="registra()" data-testid="arrivo-form">
        <label>
          Data di arrivo
          <input type="date" name="data" [(ngModel)]="data" />
        </label>
        <label>
          DDT (numero e data)
          <input name="ddt" maxlength="60" [(ngModel)]="ddt" data-testid="arrivo-ddt" />
        </label>
        <table>
          <thead>
            <tr>
              <th scope="col">Cosa è arrivato</th>
              <th scope="col">Quantità</th>
              <th scope="col">Costo unitario netto</th>
            </tr>
          </thead>
          <tbody>
            @for (r of righe; track r.rigaOrdineId) {
              <tr>
                <td>{{ r.descrizione }}</td>
                <td>
                  <input
                    class="num"
                    inputmode="decimal"
                    [name]="'q' + r.rigaOrdineId"
                    [(ngModel)]="r.quantita"
                    [attr.aria-label]="'Quantità arrivata di ' + r.descrizione"
                    data-testid="arrivo-quantita"
                  />
                  {{ r.unita }}
                </td>
                <td>
                  <input
                    class="num"
                    inputmode="decimal"
                    [name]="'c' + r.rigaOrdineId"
                    [(ngModel)]="r.costo"
                    [attr.aria-label]="'Costo unitario di ' + r.descrizione"
                    data-testid="arrivo-costo"
                  />
                </td>
              </tr>
            }
          </tbody>
        </table>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="arrivo-salva">Registra l'arrivo</ion-button>
        <ion-button fill="clear" (click)="form.set(null)">Annulla</ion-button>
      </form>
    } @else if (ordine().stato === 'Inviato') {
      <ion-button fill="outline" (click)="apri()" data-testid="registra-arrivo">Registra un arrivo</ion-button>
    }

    @for (a of arrivi(); track a.id) {
      <div class="arrivo" [class.annullato]="a.annullato" data-testid="arrivo">
        <p>
          <strong>{{ giorno(a.data) }}</strong>
          @if (a.riferimentoDdt) {
            · DDT {{ a.riferimentoDdt }}
          }
          @if (a.autore) {
            · {{ a.autore }}
          }
          @if (a.annullato) {
            · Annullato
          } @else {
            <ion-button
              size="small"
              fill="clear"
              color="danger"
              [disabled]="inCorso()"
              (click)="annulla(a.id)"
              data-testid="annulla-arrivo"
              >Annulla arrivo</ion-button
            >
          }
        </p>
        <ul>
          @for (r of a.righe; track r.rigaOrdineId) {
            <li>{{ r.quantita }} × {{ r.descrizione }} a {{ euro(r.costoUnitario) }}</li>
          }
        </ul>
      </div>
    } @empty {
      <p>Nessun arrivo registrato.</p>
    }
  `,
  styles: `
    form {
      display: flex;
      flex-direction: column;
      gap: 8px;
      max-width: 720px;
      align-items: flex-start;
    }
    label {
      display: flex;
      flex-direction: column;
      font-size: 0.85rem;
    }
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      text-align: start;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      width: 90px;
      text-align: end;
    }
    .proposta {
      border: 1px solid var(--ion-color-warning);
      border-radius: 8px;
      padding: 8px 12px;
    }
    .annullato {
      opacity: 0.6;
    }
  `,
})
export class OrdineArriviComponent extends Scheda {
  private readonly api = inject(AcquistiService);

  readonly ordine = input.required<Ordine>();
  readonly aggiornato = output<Ordine>();

  readonly form = signal<RigaDaRicevere[] | null>(null);
  readonly prezzi = signal<PrezzoDaAggiornare[]>([]);
  /** Dal più recente. */
  readonly arrivi = computed(() => [...this.ordine().arrivi].reverse());
  data = oggiIso();
  ddt = '';
  readonly euro = euro;
  readonly giorno = dataIt;

  apri(): void {
    this.errore.set('');
    this.data = oggiIso();
    this.ddt = '';
    this.form.set(
      this.ordine().righe.map((r) => ({
        rigaOrdineId: r.id,
        descrizione: r.descrizione,
        unita: r.unitaMisura,
        quantita: String(Math.max(0, Math.round((r.quantita - r.ricevuto) * 1000) / 1000)),
        costo: String(r.costoNetto),
        costoProposto: r.costoNetto,
      })),
    );
  }

  async registra(): Promise<void> {
    const righe = this.form()!
      .map((r) => {
        const costo = numero(r.costo);
        return {
          rigaOrdineId: r.rigaOrdineId,
          quantita: numero(r.quantita) ?? 0,
          // Lasciato com'era: il server usa quello dell'ordine (e uno zero ordinato resta "sconosciuto").
          costoUnitario: costo === r.costoProposto ? null : costo,
        };
      })
      .filter((r) => r.quantita !== 0);
    if (!righe.length) {
      this.errore.set('Indica cosa è arrivato');
      return;
    }
    const richiesta: ArrivoInput = { data: this.data, riferimentoDdt: this.ddt || null, righe, conferma: false };
    await this.invia(richiesta);
  }

  private async invia(richiesta: ArrivoInput): Promise<void> {
    let eccedenza: string | null = null;
    await this.esegui(async () => {
      try {
        const esito = await this.api.arrivo(this.ordine().id, richiesta);
        this.form.set(null);
        this.prezzi.set(esito.prezziDaAggiornare);
        this.aggiornato.emit(esito.ordine);
        await this.avvisa('Arrivo registrato');
      } catch (e) {
        eccedenza = richiesta.conferma ? null : oltreOrdinato(e);
        if (!eccedenza) throw e;
      }
    });
    if (eccedenza && (await this.conferma(eccedenza, 'Registra comunque'))) {
      await this.invia({ ...richiesta, conferma: true });
    }
  }

  async annulla(arrivoId: number): Promise<void> {
    if (!(await this.conferma('Annullare l’arrivo? Carichi e costi generati vengono stornati.', 'Annulla arrivo')))
      return;
    await this.esegui(async () => {
      this.aggiornato.emit(await this.api.annullaArrivo(arrivoId));
      this.prezzi.set([]);
    });
  }

  async aggiornaPrezzo(p: PrezzoDaAggiornare): Promise<void> {
    await this.esegui(async () => {
      await this.api.aggiornaPrezzo(p);
      this.scarta(p);
      await this.avvisa('Prezzo del fornitore aggiornato');
    });
  }

  scarta(p: PrezzoDaAggiornare): void {
    this.prezzi.update((x) => x.filter((y) => y !== p));
  }
}

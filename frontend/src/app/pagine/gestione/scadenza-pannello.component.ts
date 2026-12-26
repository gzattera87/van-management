import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AlertController, IonButton, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import {
  METODI,
  ScadenzarioService,
  type Metodo,
  type SchedaScadenza,
  type VoceScadenza,
} from '../../core/scadenzario.service';

/** Dettaglio di una scadenza: pagamento rapido, pagamenti registrati, compensazione e modifica delle libere. */
@Component({
  selector: 'app-scadenza-pannello',
  imports: [FormsModule, RouterLink, IonButton, IonText],
  template: `
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-pannello">{{ errore() }}</p></ion-text
      >
    }
    @if (scheda(); as d) {
      @let s = d.scadenza;
      @if (s.fatturaId) {
        <p><a [routerLink]="['/gestione/fatture', s.fatturaId]">Apri la fattura</a></p>
      }

      @if (s.residuo !== 0) {
        <div class="riga">
          <label>
            Importo
            <input inputmode="decimal" size="10" [(ngModel)]="importo" data-testid="pagamento-importo" />
          </label>
          <label>
            Data
            <input type="date" [(ngModel)]="data" [max]="oggi" data-testid="pagamento-data" />
          </label>
          <label>
            Metodo
            <select [(ngModel)]="metodo" data-testid="pagamento-metodo">
              @for (m of metodi; track m) {
                <option [value]="m">{{ m }}</option>
              }
            </select>
          </label>
          <label>
            Note
            <input maxlength="500" [(ngModel)]="note" />
          </label>
          <ion-button size="small" (click)="paga()" [disabled]="inCorso()" data-testid="registra-pagamento">
            {{ s.verso === 'Incasso' ? 'Registra incasso' : 'Registra pagamento' }}
          </ion-button>
        </div>
      }

      @if (d.pagamenti.length) {
        <ul data-testid="pagamenti">
          @for (p of d.pagamenti; track p.id) {
            <li>
              {{ giorno(p.data) }} · {{ euro(p.importo) }} · {{ p.compensazione ? p.note : p.metodo }}
              @if (!p.compensazione && p.note) {
                · {{ p.note }}
              }
              <ion-button size="small" fill="clear" color="danger" (click)="annulla(p.id)" data-testid="annulla"
                >Annulla</ion-button
              >
            </li>
          }
        </ul>
      }

      @if (note_().length) {
        <div class="riga">
          <label>
            {{ s.importo > 0 ? 'Compensa con la nota di credito' : 'Compensa con la fattura' }}
            <select [(ngModel)]="altra" data-testid="compensa-con">
              @for (n of note_(); track n.id) {
                <option [ngValue]="n.id">{{ n.descrizione }} ({{ euro(n.residuo) }})</option>
              }
            </select>
          </label>
          <ion-button size="small" fill="outline" (click)="compensa()" [disabled]="inCorso()" data-testid="compensa"
            >Compensa</ion-button
          >
        </div>
      }

      @if (!s.fatturaId && !s.fatturaFornitoreId) {
        <div class="riga">
          <label>
            Descrizione
            <input maxlength="200" [(ngModel)]="descrizione" data-testid="modifica-descrizione" />
          </label>
          <label>
            Scadenza
            <input type="date" [(ngModel)]="scadeIl" />
          </label>
          <label>
            Importo
            <input inputmode="decimal" size="10" [(ngModel)]="nuovoImporto" data-testid="modifica-importo" />
          </label>
          @if (s.inSerie) {
            <label class="spunta">
              <input type="checkbox" [(ngModel)]="successive" data-testid="tutte-successive" />
              Anche le successive non pagate
            </label>
          }
          <ion-button size="small" fill="outline" (click)="salva()" [disabled]="inCorso()" data-testid="salva-scadenza"
            >Salva</ion-button
          >
          <ion-button size="small" fill="clear" color="danger" (click)="elimina()" data-testid="elimina-scadenza"
            >Elimina</ion-button
          >
        </div>
      }
    }
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 12px;
      margin: 8px 0;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .spunta {
      flex-direction: row;
      align-items: center;
    }
  `,
})
export class ScadenzaPannelloComponent implements OnInit {
  private readonly api = inject(ScadenzarioService);
  private readonly avvisi = inject(AlertController);

  readonly scadenzaId = input.required<number>();
  /** Qualcosa è cambiato: l'elenco va ricaricato. */
  readonly cambiata = output<void>();
  readonly eliminata = output<void>();

  readonly scheda = signal<SchedaScadenza | null>(null);
  /** Documenti di segno opposto, ancora aperti, dello stesso soggetto. */
  readonly note_ = signal<VoceScadenza[]>([]);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly euro = euro;
  readonly giorno = dataIt;
  readonly metodi = METODI;
  readonly oggi = oggiIso();

  importo = '';
  data = this.oggi;
  metodo: Metodo = 'Bonifico';
  note = '';
  altra: number | null = null;
  descrizione = '';
  scadeIl = '';
  nuovoImporto = '';
  successive = false;

  ngOnInit(): void {
    void this.carica();
  }

  private async carica(): Promise<void> {
    try {
      const d = await this.api.scheda(this.scadenzaId());
      const s = d.scadenza;
      this.scheda.set(d);
      this.metodo = s.metodoProposto;
      this.importo = String(s.residuo).replace('.', ',');
      this.descrizione = s.descrizione;
      this.scadeIl = s.data;
      this.nuovoImporto = String(s.importo).replace('.', ',');
      let opposte: VoceScadenza[] = [];
      if (s.soggettoId && s.residuo !== 0) {
        const p = await this.api.elenco({
          soggettoId: s.soggettoId,
          verso: s.verso,
          stato: 'Aperte',
          dimensione: 200,
        });
        opposte = p.elementi.filter((x) => Math.sign(x.residuo) === -Math.sign(s.residuo));
      }
      this.note_.set(opposte);
      this.altra = opposte[0]?.id ?? null;
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private async esegui(azione: () => Promise<unknown>): Promise<boolean> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
      return true;
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return false;
    } finally {
      this.inCorso.set(false);
    }
  }

  private async aggiorna(azione: () => Promise<unknown>): Promise<void> {
    if (!(await this.esegui(azione))) return;
    this.cambiata.emit();
    await this.carica();
  }

  async paga(): Promise<void> {
    const importo = numero(this.importo);
    if (!importo) {
      this.errore.set('Indica l’importo');
      return;
    }
    await this.aggiorna(async () => {
      await this.api.paga(this.scadenzaId(), {
        importo,
        data: this.data,
        metodo: this.metodo,
        note: this.note || null,
      });
      this.note = '';
    });
  }

  async annulla(id: number): Promise<void> {
    await this.aggiorna(() => this.api.annullaPagamento(id));
  }

  async compensa(): Promise<void> {
    const altra = this.altra;
    if (altra === null) return;
    const s = this.scheda()!.scadenza;
    // La fattura è quella positiva, la nota quella negativa.
    await this.aggiorna(() => (s.importo > 0 ? this.api.compensa(s.id, altra) : this.api.compensa(altra, s.id)));
  }

  async salva(): Promise<void> {
    const s = this.scheda()!.scadenza;
    await this.aggiorna(() =>
      this.api.salva(s.id, {
        verso: s.verso,
        descrizione: this.descrizione,
        data: this.scadeIl,
        importo: numero(this.nuovoImporto) ?? 0,
        soggettoId: s.soggettoId,
        note: s.note,
        tutteLeSuccessive: this.successive,
      }),
    );
  }

  async elimina(): Promise<void> {
    const avviso = await this.avvisi.create({
      header: 'Eliminare la scadenza?',
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Elimina', role: 'destructive' },
      ],
    });
    await avviso.present();
    if ((await avviso.onDidDismiss()).role !== 'destructive') return;
    if (await this.esegui(() => this.api.elimina(this.scadenzaId()))) this.eliminata.emit();
  }
}

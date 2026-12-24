import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonSearchbar, IonText } from '@ionic/angular';

import { DIMENSIONE_PAGINA } from '../../core/anagrafiche.service';
import { ArticoliService, alberoCategorie } from '../../core/articoli.service';
import { euro, numero } from '../../core/formati';
import { ListiniService, type Listino, type PrezzoListino } from '../../core/listini.service';
import { Scheda } from '../../shared/scheda';

/** Un listino di vendita: i suoi dati e i prezzi per articolo, modificabili in riga. */
@Component({
  selector: 'app-listino-vendita',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonSearchbar, IonText],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/listini">← Listini</a>
      <h1 data-testid="titolo">{{ listino()?.nome ?? 'Nuovo listino' }}</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      <form class="dati" (ngSubmit)="salva()">
        <label>
          Nome
          <input name="nome" maxlength="100" [(ngModel)]="nome" data-testid="campo-nome" />
        </label>
        <label>
          Descrizione
          <input name="descrizione" maxlength="500" [(ngModel)]="descrizione" data-testid="campo-descrizione" />
        </label>
        @if (listino()) {
          <label class="riga">
            <input type="checkbox" name="attivo" [(ngModel)]="attivo" data-testid="campo-attivo" />
            Attivo
          </label>
        }
        <div>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          @if (listino()) {
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
              Elimina
            </ion-button>
          }
        </div>
      </form>

      @if (listino()) {
        <h2>Prezzi</h2>
        <p>Un articolo senza prezzo nel listino si vende al prezzo base. Il listino non cambia i costi.</p>
        <div class="filtri">
          <ion-searchbar
            [debounce]="300"
            placeholder="Cerca un articolo"
            aria-label="Cerca un articolo"
            data-testid="cerca"
            (ionInput)="cerca($event.detail.value ?? '')"
          />
          <label>
            Categoria
            <select [ngModel]="categoriaId()" (ngModelChange)="filtraCategoria($event)" data-testid="categoria">
              <option [ngValue]="null">Tutte</option>
              @for (c of categorie(); track c.id) {
                <option [ngValue]="c.id">{{ c.etichetta }}</option>
              }
            </select>
          </label>
          <label class="riga">
            <input
              type="checkbox"
              [ngModel]="soloImpostati()"
              (ngModelChange)="filtraImpostati($event)"
              data-testid="solo-impostati"
            />
            Solo quelli con un prezzo nel listino
          </label>
        </div>

        <div class="scorri">
          <table>
            <thead>
              <tr>
                <th scope="col">Articolo</th>
                <th scope="col">U.M.</th>
                <th scope="col" class="num">Prezzo base</th>
                <th scope="col" class="num">Prezzo nel listino</th>
                <th scope="col" class="num">Costo</th>
                <th scope="col" class="num">Margine</th>
              </tr>
            </thead>
            <tbody>
              @for (p of prezzi(); track p.articoloId) {
                <tr data-testid="riga-prezzo">
                  <td>{{ p.codice }} · {{ p.descrizione }}</td>
                  <td>{{ p.unita }}</td>
                  <td class="num">{{ euro(p.prezzoBase) }}</td>
                  <td class="num">
                    <input
                      inputmode="decimal"
                      size="8"
                      [attr.aria-label]="'Prezzo nel listino di ' + p.codice"
                      [value]="p.prezzo ?? ''"
                      (change)="imposta(p, $event)"
                      data-testid="prezzo"
                    />
                  </td>
                  <td class="num">{{ p.costo === null ? '—' : euro(p.costo) }}</td>
                  <td class="num" data-testid="margine">{{ percentuale(p.margine) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (!prezzi().length) {
          <p data-testid="nessuno">Nessun articolo.</p>
        }
        <nav aria-label="Pagine">
          <ion-button fill="clear" [disabled]="pagina() <= 1" (click)="vaiPagina(pagina() - 1)">Precedente</ion-button>
          <span>Pagina {{ pagina() }} di {{ pagine() }}</span>
          <ion-button fill="clear" [disabled]="pagina() >= pagine()" (click)="vaiPagina(pagina() + 1)"
            >Successiva</ion-button
          >
        </nav>
      }
    </ion-content>
  `,
  styles: `
    .dati {
      display: flex;
      flex-direction: column;
      gap: 12px;
      max-width: 520px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    label.riga {
      flex-direction: row;
      align-items: center;
    }
    .filtri {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px 16px;
    }
    .filtri ion-searchbar {
      flex: 1 1 240px;
      padding-inline: 0;
    }
    .scorri {
      overflow-x: auto;
    }
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      text-align: left;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      text-align: right;
    }
  `,
})
export class ListinoVenditaPage extends Scheda implements OnInit {
  private readonly api = inject(ListiniService);
  private readonly apiArticoli = inject(ArticoliService);
  private readonly router = inject(Router);

  /** Assente per un listino nuovo. */
  readonly id = input<string>();
  readonly listino = signal<Listino | null>(null);
  readonly prezzi = signal<PrezzoListino[]>([]);
  readonly categorie = signal<{ id: number; etichetta: string }[]>([]);
  readonly q = signal('');
  readonly categoriaId = signal<number | null>(null);
  readonly soloImpostati = signal(false);
  readonly pagina = signal(1);
  private readonly totale = signal(0);
  readonly pagine = computed(() => Math.max(1, Math.ceil(this.totale() / DIMENSIONE_PAGINA)));

  nome = '';
  descrizione = '';
  attivo = true;
  /** Scarta le risposte di una ricerca superata. */
  private richiesta = 0;

  readonly euro = euro;
  readonly percentuale = (v: number | null): string => (v === null ? '—' : `${v.toLocaleString('it-IT')}%`);

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    if (!id) return;
    await this.esegui(async () => {
      this.mostra(await this.api.listino(id));
      this.categorie.set(alberoCategorie(await this.apiArticoli.categorie()));
      await this.carica();
    });
  }

  private mostra(l: Listino): void {
    this.listino.set(l);
    this.nome = l.nome;
    this.descrizione = l.descrizione ?? '';
    this.attivo = l.attivo;
  }

  private async carica(): Promise<void> {
    const numeroRichiesta = ++this.richiesta;
    const r = await this.api.prezzi(this.listino()!.id, {
      q: this.q(),
      ordina: 'codice',
      pagina: this.pagina(),
      disattivati: false,
      filtri: {
        ...(this.categoriaId() === null ? {} : { categoriaId: String(this.categoriaId()) }),
        ...(this.soloImpostati() ? { soloImpostati: 'true' } : {}),
      },
    });
    if (numeroRichiesta !== this.richiesta) return;
    this.prezzi.set(r.elementi);
    this.totale.set(r.totale);
  }

  async salva(): Promise<void> {
    if (!this.nome.trim()) {
      this.errore.set('Indica il nome');
      return;
    }
    const attuale = this.listino();
    await this.esegui(async () => {
      const salvato = await this.api.salva(
        {
          nome: this.nome.trim(),
          descrizione: this.descrizione.trim() || null,
          ...(attuale ? { attivo: this.attivo, xmin: attuale.xmin } : {}),
        },
        attuale?.id,
      );
      this.mostra(salvato);
      await this.avvisa('Listino salvato');
      if (!attuale) await this.router.navigate(['/gestione/listini', salvato.id], { replaceUrl: true });
    });
  }

  async elimina(): Promise<void> {
    const l = this.listino()!;
    if (!(await this.conferma(`Eliminare il listino ${l.nome}? Se è in uso viene solo disattivato.`))) return;
    await this.esegui(async () => {
      await this.api.elimina(l.id);
      await this.router.navigateByUrl('/gestione/listini');
    });
  }

  /** Campo vuoto: l'articolo torna al prezzo base. */
  async imposta(p: PrezzoListino, e: Event): Promise<void> {
    const campo = e.target as HTMLInputElement;
    const prezzo = numero(campo.value.trim());
    // Se non si salva, la casella torna a mostrare ciò che c'è nel listino.
    const ripristina = () => (campo.value = String(p.prezzo ?? ''));
    if (campo.value.trim() && prezzo === null) {
      this.errore.set(`Prezzo non valido per ${p.codice}`);
      ripristina();
      return;
    }
    const id = this.listino()!.id;
    let scritto = false;
    await this.esegui(async () => {
      if (prezzo === null) {
        await this.api.togliPrezzo(id, p.articoloId);
        scritto = true;
        // Il margine torna quello sul prezzo base: lo ricalcola il server.
        await this.carica();
      } else {
        const salvato = await this.api.impostaPrezzo(id, p.articoloId, prezzo);
        scritto = true;
        this.prezzi.update((righe) => righe.map((r) => (r.articoloId === salvato.articoloId ? salvato : r)));
      }
    });
    if (!scritto) ripristina();
  }

  cerca(q: string): Promise<boolean> {
    this.q.set(q);
    return this.ricomincia();
  }
  filtraCategoria(id: number | null): Promise<boolean> {
    this.categoriaId.set(id);
    return this.ricomincia();
  }
  filtraImpostati(solo: boolean): Promise<boolean> {
    this.soloImpostati.set(solo);
    return this.ricomincia();
  }
  vaiPagina(pagina: number): Promise<boolean> {
    this.pagina.set(pagina);
    return this.esegui(() => this.carica());
  }
  private ricomincia(): Promise<boolean> {
    return this.vaiPagina(1);
  }
}

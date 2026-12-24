import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, ToastController } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { oggiIso } from '../../core/formati';
import {
  DURATE_RAPIDE,
  MINUTI_MASSIMI_GIORNO,
  OreService,
  formatoMinuti,
  type CommessaPerOre,
  type OreInput,
} from '../../core/ore.service';
import { SincronizzazioneService } from '../../core/sincronizzazione.service';

const MAX_RECENTI = 5;

/**
 * Registrazione rapida: commessa (le ultime usate in cima), fase, durata a pulsanti, note. Senza rete la registrazione
 * resta sul dispositivo e parte da sola al ritorno della connessione.
 */
@Component({
  selector: 'app-registra-ore',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText],
  styles: `
    label {
      display: block;
      margin-top: 12px;
      font-weight: 600;
    }
    select,
    input,
    textarea {
      width: 100%;
      min-height: 44px;
      font: inherit;
      padding: 6px 8px;
      box-sizing: border-box;
    }
    .durate {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin-top: 6px;
      align-items: center;
    }
    .recenti {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin-top: 6px;
    }
    .valore {
      font-size: 1.4rem;
      font-weight: 700;
      margin: 0 8px;
    }
  `,
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/officina/oggi">← Oggi</a>
      <h1>Registra ore</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      <label for="data">Giorno</label>
      <input id="data" type="date" [max]="oggi" [(ngModel)]="data" data-testid="campo-data" />

      <label for="commessa">Commessa</label>
      @if (recenti().length) {
        <div class="recenti">
          @for (c of recenti(); track c.id) {
            <ion-button
              size="small"
              [fill]="commessaId() === c.id ? 'solid' : 'outline'"
              (click)="scegliCommessa(c.id)"
              [attr.data-testid]="'recente-' + c.id"
              >{{ c.numero }}/{{ c.anno }}</ion-button
            >
          }
        </div>
      }
      <select
        id="commessa"
        [ngModel]="commessaId()"
        (ngModelChange)="scegliCommessa($event)"
        data-testid="campo-commessa"
      >
        <option [ngValue]="null">Attività interna (pulizia, magazzino…)</option>
        @for (c of commesse(); track c.id) {
          <option [ngValue]="c.id">{{ c.numero }}/{{ c.anno }} · {{ c.titolo }} · {{ c.cliente }}</option>
        }
      </select>

      @if (commessa(); as c) {
        @if (c.fasi.length) {
          <label for="fase">Fase</label>
          <select id="fase" [(ngModel)]="faseId" data-testid="campo-fase">
            <option [ngValue]="null">Nessuna fase in particolare</option>
            @for (f of c.fasi; track f.id) {
              <option [ngValue]="f.id">{{ f.descrizione }}</option>
            }
          </select>
        }
      }

      <label>Durata</label>
      <div class="durate">
        @for (m of durate(); track m) {
          <ion-button
            size="small"
            [fill]="minuti() === m ? 'solid' : 'outline'"
            (click)="minuti.set(m)"
            [attr.data-testid]="'durata-' + m"
            >{{ formato(m) }}</ion-button
          >
        }
      </div>
      <div class="durate">
        <ion-button size="small" fill="outline" (click)="cambia(-passo())" data-testid="meno" aria-label="Meno">−</ion-button>
        <span class="valore" data-testid="durata-scelta">{{ minuti() ? formato(minuti()) : '—' }}</span>
        <ion-button size="small" fill="outline" (click)="cambia(passo())" data-testid="piu" aria-label="Più">+</ion-button>
      </div>

      <label for="note">Note{{ commessaId() === null ? ' (obbligatorie)' : '' }}</label>
      <textarea id="note" rows="2" maxlength="500" [(ngModel)]="note" data-testid="campo-note"></textarea>

      <ion-button expand="block" class="ion-margin-top" [disabled]="inCorso()" (click)="salva()" data-testid="salva"
        >Salva</ion-button
      >
    </ion-content>
  `,
})
export class RegistraOrePage implements OnInit {
  private readonly ore = inject(OreService);
  private readonly sync = inject(SincronizzazioneService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastController);

  readonly oggi = oggiIso();
  readonly formato = formatoMinuti;
  data = this.oggi;
  faseId: number | null = null;
  note = '';
  private lavoro: { id: number; faseId: number } | null = null;
  private readonly rotta = inject(ActivatedRoute);

  readonly commesse = signal<CommessaPerOre[]>([]);
  readonly passo = signal(15);
  readonly commessaId = signal<number | null>(null);
  readonly minuti = signal(0);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  private readonly idRecenti = signal<number[]>([]);

  readonly commessa = computed(() => this.commesse().find((c) => c.id === this.commessaId()) ?? null);
  readonly recenti = computed(() =>
    this.idRecenti().flatMap((id) => this.commesse().find((c) => c.id === id) ?? []),
  );
  readonly durate = computed(() => DURATE_RAPIDE.filter((m) => m % this.passo() === 0));

  async ngOnInit(): Promise<void> {
    this.idRecenti.set(this.leggiRecenti());
    let elenco = await this.sync.commesseLocali();
    if (!elenco) {
      try {
        elenco = await this.ore.commesse();
      } catch (e) {
        this.errore.set(messaggioErroreApi(e));
      }
    }
    this.passo.set(elenco?.passoMinuti ?? 15);
    this.commesse.set(elenco?.commesse ?? []);
    this.precompila();
  }

  /** "Registra" dall'agenda: commessa, fase e durata sono già quelle del lavoro. */
  private precompila(): void {
    const q = this.rotta.snapshot.queryParamMap;
    const commessa = this.commesse().find((c) => c.id === Number(q.get('commessa')));
    if (!commessa) return;
    this.scegliCommessa(commessa.id);
    const faseId = Number(q.get('fase'));
    if (commessa.fasi.some((f) => f.id === faseId)) {
      this.faseId = faseId;
      this.lavoro = { id: Number(q.get('lavoro')), faseId };
    }
    this.minuti.set(Math.min(MINUTI_MASSIMI_GIORNO, Math.max(0, Number(q.get('minuti')) || 0)));
  }

  scegliCommessa(id: number | null): void {
    this.commessaId.set(id);
    this.faseId = null;
  }

  cambia(delta: number): void {
    this.minuti.update((m) => Math.min(MINUTI_MASSIMI_GIORNO, Math.max(0, m + delta)));
  }

  async salva(): Promise<void> {
    this.errore.set('');
    const minuti = this.minuti();
    if (!this.data) return void this.errore.set('Indica il giorno');
    if (this.data > this.oggi) return void this.errore.set('Non puoi registrare ore future');
    if (minuti <= 0) return void this.errore.set('Scegli la durata');
    const note = this.note.trim();
    if (this.commessaId() === null && !note) return void this.errore.set('Per un’attività interna scrivi che cosa hai fatto');

    const input: OreInput = {
      data: this.data,
      commessaId: this.commessaId(),
      faseId: this.commessaId() === null ? null : this.faseId,
      tipoLavorazioneId: null,
      minuti,
      note: note || null,
      chiaveClient: crypto.randomUUID(),
      // Cambiando fase la registrazione non è più quella del lavoro pianificato.
      lavoroPianificatoId: this.lavoro && this.lavoro.faseId === this.faseId ? this.lavoro.id : null,
    };
    this.inCorso.set(true);
    try {
      const esito = await this.ore.registraODifferisci(input);
      if (input.commessaId !== null) this.ricorda(input.commessaId);
      const avvisi = 'inviata' in esito ? esito.inviata.avvisi : [];
      await this.avvisa(
        'accodata' in esito ? 'Salvata sul dispositivo: la invio appena torna la rete' : ['Ore registrate', ...avvisi].join(' · '),
        'accodata' in esito || avvisi.length ? 'warning' : 'success',
      );
      await this.router.navigateByUrl('/officina/oggi');
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string, color: string): Promise<void> {
    await (await this.toast.create({ message, duration: 3500, color, position: 'top' })).present();
  }

  private chiaveRecenti(): string {
    return `ore-recenti-${this.azienda.aziendaId()}`;
  }

  private leggiRecenti(): number[] {
    try {
      const v = JSON.parse(localStorage.getItem(this.chiaveRecenti()) ?? '[]') as unknown;
      return Array.isArray(v) ? v.filter((x): x is number => typeof x === 'number') : [];
    } catch {
      return [];
    }
  }

  private ricorda(id: number): void {
    const elenco = [id, ...this.leggiRecenti().filter((x) => x !== id)].slice(0, MAX_RECENTI);
    try {
      localStorage.setItem(this.chiaveRecenti(), JSON.stringify(elenco));
    } catch {
      /* archivio non disponibile */
    }
  }
}

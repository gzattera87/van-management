import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { addIcons } from 'ionicons';
import { chevronBack, chevronForward, lockClosedOutline } from 'ionicons/icons';
import {
  IonButton, IonButtons, IonContent, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonNote, IonTitle, IonToolbar,
  ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno, etichettaMese, isoData, oggiIso } from '../../core/formati';
import { InterventiService } from '../../core/interventi.service';
import { GiornoRiepilogo, RiepilogoMese } from '../../core/modelli';
import { StatoMeseService } from '../../core/periodi.service';

interface Cella { data: string; giorno: number; minuti: number; futuro: boolean }

/** Scheda "Storico": calendario del mese con le ore di ogni giorno; un tocco apre la giornata. */
@Component({
  selector: 'app-storico',
  imports: [IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonList, IonItem, IonLabel, IonNote],
  styles: `
    .totale { text-align: center; padding: 8px 16px; }
    .totale strong { font-size: 1.4rem; }
    .griglia { display: grid; grid-template-columns: repeat(7, 1fr); gap: 4px; padding: 0 8px; }
    .intestazione { text-align: center; font-size: 0.75rem; color: var(--ion-color-medium); }
    .cella {
      min-height: 52px; border-radius: 8px; padding: 4px; text-align: center; font-size: 0.8rem;
      background: var(--ion-color-step-50, #f4f5f8); border: none; color: inherit;
    }
    .cella.lavorato { background: var(--ion-color-primary); color: var(--ion-color-primary-contrast); }
    .cella.oggi { outline: 2px solid var(--ion-color-secondary); }
    .cella.futuro { opacity: 0.4; }
    .cella .ore { display: block; font-weight: 600; margin-top: 2px; font-size: 0.75rem; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="sposta(-1)" aria-label="Mese precedente" data-testid="mese-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="mese">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(1)" [disabled]="meseCorrente()" aria-label="Mese successivo" data-testid="mese-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <div class="totale"><strong data-testid="totale-mese">{{ durata(riepilogo()?.minutiTotali ?? 0) }}</strong> <ion-note>nel mese</ion-note></div>
      @if (!modificabile()) {
        <p class="ion-text-center" data-testid="mese-chiuso"><ion-note><ion-icon name="lock-closed-outline" /> Mese chiuso alle modifiche</ion-note></p>
      }

      <div class="griglia">
        @for (g of intestazioni; track $index) { <div class="intestazione">{{ g }}</div> }
        @for (c of celle(); track $index) {
          @if (c) {
            <button class="cella" [class.lavorato]="c.minuti > 0" [class.oggi]="c.data === oggi" [class.futuro]="c.futuro"
              [disabled]="c.futuro" (click)="apri(c.data)" [attr.data-testid]="'giorno-' + c.giorno">
              {{ c.giorno }}
              @if (c.minuti) { <span class="ore">{{ durata(c.minuti) }}</span> }
            </button>
          } @else {
            <div></div>
          }
        }
      </div>

      <ion-list>
        @for (g of giorniLavorati(); track g.data) {
          <ion-item button [detail]="registraOre()" (click)="apri(g.data)" data-testid="giorno-lavorato">
            <ion-label>
              <h3>{{ etichettaGiorno(g.data) }}</h3>
              <p>{{ g.clienti.join(' · ') }}</p>
            </ion-label>
            <ion-note slot="end">{{ durata(g.minuti) }}</ion-note>
          </ion-item>
        } @empty {
          <ion-item lines="none"><ion-label color="medium">Nessun intervento nel mese</ion-label></ion-item>
        }
      </ion-list>
    </ion-content>`,
})
export class StoricoPage implements ViewWillEnter {
  private readonly api = inject(InterventiService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastController);
  private readonly statoMese = inject(StatoMeseService);
  readonly registraOre = inject(AziendaCorrenteService).registraOre;

  readonly oggi = oggiIso();
  readonly durata = durata;
  readonly etichettaGiorno = etichettaGiorno;
  readonly intestazioni = ['L', 'M', 'M', 'G', 'V', 'S', 'D'];
  readonly anno = signal(new Date().getFullYear());
  readonly mese = signal(new Date().getMonth() + 1);
  readonly riepilogo = signal<RiepilogoMese | null>(null);
  readonly modificabile = signal(true);

  readonly titolo = computed(() => etichettaMese(this.anno(), this.mese()));
  readonly meseCorrente = computed(() => {
    const d = new Date();
    return this.anno() > d.getFullYear() || (this.anno() === d.getFullYear() && this.mese() >= d.getMonth() + 1);
  });
  readonly giorniLavorati = computed<GiornoRiepilogo[]>(() => this.riepilogo()?.giorni ?? []);

  /** Celle del calendario, a partire dal lunedì; null per i giorni fuori mese. */
  readonly celle = computed<(Cella | null)[]>(() => {
    const anno = this.anno();
    const mese = this.mese();
    const minuti = new Map(this.giorniLavorati().map((g) => [g.data, g.minuti]));
    const primo = new Date(anno, mese - 1, 1);
    const vuote = (primo.getDay() + 6) % 7;
    const giorni = new Date(anno, mese, 0).getDate();
    const celle: (Cella | null)[] = Array.from({ length: vuote }, () => null);
    for (let g = 1; g <= giorni; g++) {
      const data = isoData(new Date(anno, mese - 1, g));
      celle.push({ data, giorno: g, minuti: minuti.get(data) ?? 0, futuro: data > this.oggi });
    }
    return celle;
  });

  constructor() {
    addIcons({ chevronBack, chevronForward, lockClosedOutline });
  }

  ionViewWillEnter() { void this.carica(); }

  async sposta(mesi: number) {
    const d = new Date(this.anno(), this.mese() - 1 + mesi, 1);
    this.anno.set(d.getFullYear());
    this.mese.set(d.getMonth() + 1);
    await this.carica();
  }

  async carica() {
    const [anno, mese] = [this.anno(), this.mese()];
    try {
      void this.statoMese.leggi(anno, mese)
        .then((s) => { if (anno === this.anno() && mese === this.mese()) this.modificabile.set(s.modificabile); })
        .catch(() => this.modificabile.set(true));
      const r = await this.api.riepilogoMese(anno, mese);
      if (anno === this.anno() && mese === this.mese()) this.riepilogo.set(r);
    } catch (e) {
      this.riepilogo.set(null);
      const t = await this.toast.create({ message: messaggioErroreApi(e), duration: 3000, color: 'danger' });
      await t.present();
    }
  }

  /** Apre la giornata nella scheda Oggi (solo per chi registra ore). */
  apri(data: string) {
    if (!this.registraOre()) return;
    return this.router.navigate(['/oggi'], { queryParams: { data } });
  }
}

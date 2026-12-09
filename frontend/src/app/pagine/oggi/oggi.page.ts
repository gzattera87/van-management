import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { addIcons } from 'ionicons';
import { add, alertCircleOutline, chevronBack, chevronForward, lockClosedOutline } from 'ionicons/icons';
import {
  IonButton, IonButtons, IonCard, IonCardContent, IonCardHeader, IonCardSubtitle, IonCardTitle, IonContent, IonFab,
  IonFabButton, IonHeader, IonIcon, IonNote, IonText, IonTitle, IonToolbar, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno, numeroIt, oggiIso, spostaGiorni } from '../../core/formati';
import { InterventiService } from '../../core/interventi.service';
import { AVVISO_OLTRE_10_ORE, Intervento } from '../../core/modelli';
import { StatoMeseService } from '../../core/periodi.service';

/** Scheda "Oggi": interventi della giornata scelta con il totale ore e il pulsante per aggiungerne uno. */
@Component({
  selector: 'app-oggi',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonCard, IonCardHeader, IonCardTitle,
    IonCardSubtitle, IonCardContent, IonNote, IonText, IonFab, IonFabButton,
  ],
  styles: `
    .totale { text-align: center; padding: 8px 16px 0; }
    .totale strong { font-size: 1.6rem; }
    ion-card { margin-bottom: 8px; }
    ul { margin: 4px 0 0; padding-left: 18px; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="sposta(-1)" aria-label="Giorno precedente" data-testid="giorno-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="giorno">{{ etichetta() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(1)" [disabled]="eOggi()" aria-label="Giorno successivo" data-testid="giorno-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <div class="totale">
        <strong data-testid="totale-ore">{{ totale() }}</strong>
        <ion-note> · {{ interventi().length }} {{ interventi().length === 1 ? 'intervento' : 'interventi' }}</ion-note>
      </div>
      @if (oltre10()) {
        <ion-text color="warning"><p class="ion-text-center" data-testid="avviso-10-ore"><ion-icon name="alert-circle-outline" /> Più di 10 ore oggi: controlla</p></ion-text>
      }

      @for (i of interventi(); track i.id) {
        <ion-card button (click)="apri(i)" data-testid="card-intervento">
          <ion-card-header>
            <ion-card-title>{{ i.clienteNome }}</ion-card-title>
            <ion-card-subtitle>{{ i.indirizzoEtichetta ? i.indirizzoEtichetta + ' · ' : '' }}{{ i.indirizzo }}</ion-card-subtitle>
          </ion-card-header>
          <ion-card-content>
            <ul>
              @for (r of i.attivita; track $index) { <li>{{ r.nome }} {{ durata(r.minuti) }}{{ r.descrizione ? ' (' + r.descrizione + ')' : '' }}</li> }
            </ul>
            @if (i.attrezzature.length) {
              <p>{{ attrezzature(i) }}</p>
            }
            <p>{{ i.mezzoNome ?? 'Senza mezzo (con un collega)' }}</p>
          </ion-card-content>
        </ion-card>
      } @empty {
        @if (caricato()) { <p class="ion-padding ion-text-center"><ion-note>Nessun intervento in questa giornata</ion-note></p> }
      }

      @if (!modificabile()) {
        <p class="ion-text-center" data-testid="mese-chiuso"><ion-note><ion-icon name="lock-closed-outline" /> Mese chiuso alle modifiche</ion-note></p>
      } @else {
        <ion-fab slot="fixed" vertical="bottom" horizontal="end">
          <ion-fab-button (click)="nuovo()" aria-label="Nuovo intervento" data-testid="nuovo-intervento"><ion-icon name="add" /></ion-fab-button>
        </ion-fab>
      }
    </ion-content>`,
})
export class OggiPage implements ViewWillEnter {
  private readonly api = inject(InterventiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastController);
  private readonly statoMese = inject(StatoMeseService);

  readonly data = signal(oggiIso());
  readonly interventi = signal<Intervento[]>([]);
  readonly caricato = signal(false);
  /** Il mese della giornata accetta nuovi interventi e modifiche (per il ruolo corrente). */
  readonly modificabile = signal(true);
  readonly etichetta = computed(() => etichettaGiorno(this.data()));
  readonly eOggi = computed(() => this.data() >= oggiIso());
  readonly minuti = computed(() => this.interventi().reduce((s, i) => s + i.minutiTotali, 0));
  readonly totale = computed(() => (this.minuti() ? durata(this.minuti()) : '0 h'));
  readonly oltre10 = computed(() => this.interventi().some((i) => i.avvisi.includes(AVVISO_OLTRE_10_ORE)));
  readonly durata = durata;

  constructor() {
    addIcons({ add, chevronBack, chevronForward, alertCircleOutline, lockClosedOutline });
  }

  /** `?data=` arriva dallo Storico o dal modulo dopo il salvataggio. */
  ionViewWillEnter() {
    const d = this.route.snapshot.queryParamMap.get('data');
    if (d && /^\d{4}-\d{2}-\d{2}$/.test(d)) this.data.set(d > oggiIso() ? oggiIso() : d);
    void this.carica();
  }

  async sposta(giorni: number) {
    this.data.set(spostaGiorni(this.data(), giorni));
    await this.router.navigate([], { queryParams: { data: this.data() }, replaceUrl: true });
    await this.carica();
  }

  async carica() {
    const data = this.data();
    try {
      void this.verificaMese(data);
      const elenco = await this.api.elenco(data);
      if (data === this.data()) this.interventi.set(elenco);
    } catch (e) {
      this.interventi.set([]);
      const t = await this.toast.create({ message: messaggioErroreApi(e), duration: 3000, color: 'danger' });
      await t.present();
    } finally {
      this.caricato.set(true);
    }
  }

  /** Mese in verifica o chiuso: niente "+" e l'indicazione per l'utente. In caso di errore si lascia fare (decide il server). */
  private async verificaMese(data: string) {
    const [anno, mese] = data.split('-').map(Number);
    try {
      const s = await this.statoMese.leggi(anno, mese);
      if (data === this.data()) this.modificabile.set(s.modificabile);
    } catch {
      if (data === this.data()) this.modificabile.set(true);
    }
  }

  attrezzature(i: Intervento) {
    return i.attrezzature.map((u) => `${u.nome} ${numeroIt(u.quantita)} ${u.unitaMisura}`).join(' · ');
  }

  nuovo() { return this.router.navigate(['/oggi', 'nuovo'], { queryParams: { data: this.data() } }); }
  apri(i: Intervento) { return this.router.navigate(['/oggi', i.id]); }
}

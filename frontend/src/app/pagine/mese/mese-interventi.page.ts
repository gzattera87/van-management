import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { addIcons } from 'ionicons';
import { chevronBack, chevronForward } from 'ionicons/icons';
import {
  IonBackButton, IonBadge, IonButton, IonButtons, IonContent, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonNote, IonSelect,
  IonSelectOption, IonTitle, IonToggle, IonToolbar, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import { durata, etichettaGiorno, etichettaMese, euro, numeroIt } from '../../core/formati';
import { AdminInterventiService } from '../../core/interventi.service';
import { Cliente, Dipendente, InterventoAdmin, TotaliInterventi } from '../../core/modelli';

const PER_PAGINA = 50;

/**
 * Interventi del mese di tutti i dipendenti, filtrabili, con importi e anomalie (dalla scheda "Mese"). I filtri arrivano
 * anche dalla query string (`anno`, `mese`, `dipendenteId`, `clienteId`, `intervento` da aprire), ad es. dalle anomalie.
 */
@Component({
  selector: 'app-mese-interventi',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonBackButton, IonIcon, IonTitle, IonContent, IonList, IonItem, IonLabel, IonNote,
    IonBadge, IonSelect, IonSelectOption, IonToggle,
  ],
  styles: `
    .totali { display: grid; grid-template-columns: repeat(2, 1fr); gap: 4px 16px; padding: 8px 16px; font-size: 0.9rem; }
    .totali strong { font-size: 1.1rem; }
    .dettaglio { font-size: 0.85rem; padding: 0 16px 8px 32px; }
    .dettaglio p { margin: 2px 0; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-back-button defaultHref="/mese" text="" />
          <ion-button (click)="sposta(-1)" aria-label="Mese precedente" data-testid="mese-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="mese">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(1)" aria-label="Mese successivo" data-testid="mese-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <ion-list lines="full">
        <ion-item>
          <ion-select label="Dipendente" interface="popover" [value]="dipendenteId()" (ionChange)="filtra(() => dipendenteId.set($event.detail.value))" data-testid="filtro-dipendente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (d of dipendenti(); track d.id) { <ion-select-option [value]="d.id">{{ d.cognome }} {{ d.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select label="Cliente" interface="popover" [value]="clienteId()" (ionChange)="filtra(() => clienteId.set($event.detail.value))" data-testid="filtro-cliente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (c of clienti(); track c.id) { <ion-select-option [value]="c.id">{{ c.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-toggle [checked]="anomalie()" (ionChange)="filtra(() => anomalie.set($event.detail.checked))" data-testid="filtro-anomalie">Solo anomalie</ion-toggle>
        </ion-item>
      </ion-list>

      @if (totali(); as t) {
        <div class="totali" data-testid="totali">
          <span>Interventi <strong>{{ t.interventi }}</strong></span>
          <span>Ore <strong>{{ durata(t.minuti) }}</strong></span>
          <span>Manodopera <strong>{{ euro(t.manodopera) }}</strong></span>
          <span>Attrezzature <strong>{{ euro(t.attrezzature) }}</strong></span>
          <span>Trasferte <strong>{{ euro(t.trasferta) }}</strong></span>
          <span>Totale <strong data-testid="totale-importo">{{ euro(t.totale) }}</strong></span>
          @if (t.anomalie) { <span><ion-badge color="warning">{{ t.anomalie }} {{ t.anomalie === 1 ? 'anomalia' : 'anomalie' }}</ion-badge></span> }
        </div>
      }

      <ion-list>
        @for (i of interventi(); track i.id) {
          <ion-item button [detail]="false" (click)="espandi(i.id)" data-testid="riga-intervento">
            <ion-label>
              <h3>{{ i.clienteNome }}</h3>
              <p>{{ etichettaGiorno(i.data) }} · {{ i.dipendenteNome }} · {{ durata(i.minutiTotali) }}</p>
            </ion-label>
            @if (i.distanzaMancante) { <ion-badge slot="end" color="warning" data-testid="badge-distanza-mancante">Distanza mancante</ion-badge> }
            <ion-note slot="end" data-testid="importo">{{ euro(i.importoTotale) }}</ion-note>
          </ion-item>
          @if (aperto() === i.id) {
            <div class="dettaglio" data-testid="dettaglio">
              <p>{{ i.indirizzoEtichetta ? i.indirizzoEtichetta + ' · ' : '' }}{{ i.indirizzo }}</p>
              @for (r of i.attivita; track $index) {
                <p>{{ r.nome }} {{ durata(r.minuti) }} × {{ euro(r.tariffaApplicata) }}/h = {{ euro(r.importo) }}</p>
              }
              @for (u of i.attrezzature; track u.attrezzaturaId) {
                <p>{{ u.nome }} {{ numeroIt(u.quantita) }} {{ u.unitaMisura }} × {{ euro(u.costoApplicato) }} = {{ euro(u.importo) }}</p>
              }
              <p>
                {{ i.mezzoNome ?? 'Senza mezzo' }}
                @if (i.mezzoId !== null) {
                  · {{ i.kmTrasferta === null ? 'km non calcolabili' : numeroIt(i.kmTrasferta) + ' km' }}{{ i.kmManuali !== null ? ' (manuali)' : '' }}
                  · trasferta {{ euro(i.importoTrasferta) }}
                }
              </p>
              @if (i.note) { <p><em>{{ i.note }}</em></p> }
              <ion-button size="small" fill="outline" (click)="correggi(i.id)" data-testid="correggi">Correggi</ion-button>
            </div>
          }
        } @empty {
          @if (caricato()) { <ion-item lines="none"><ion-label color="medium">Nessun intervento</ion-label></ion-item> }
        }
      </ion-list>

      @if (altri()) {
        <div class="ion-padding"><ion-button expand="block" fill="outline" (click)="caricaAltri()" data-testid="carica-altri">Carica altri</ion-button></div>
      }
    </ion-content>`,
})
export class MeseInterventiPage implements ViewWillEnter {
  private readonly api = inject(AdminInterventiService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly toast = inject(ToastController);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly durata = durata;
  readonly euro = euro;
  readonly numeroIt = numeroIt;
  readonly etichettaGiorno = etichettaGiorno;

  readonly anno = signal(new Date().getFullYear());
  readonly mese = signal(new Date().getMonth() + 1);
  readonly dipendenteId = signal<number | null>(null);
  readonly clienteId = signal<number | null>(null);
  readonly anomalie = signal(false);
  readonly dipendenti = signal<Dipendente[]>([]);
  readonly clienti = signal<Cliente[]>([]);
  readonly interventi = signal<InterventoAdmin[]>([]);
  readonly totali = signal<TotaliInterventi | null>(null);
  readonly pagina = signal(1);
  readonly aperto = signal<number | null>(null);
  readonly caricato = signal(false);

  readonly titolo = computed(() => etichettaMese(this.anno(), this.mese()));
  readonly altri = computed(() => (this.totali()?.interventi ?? 0) > this.interventi().length);

  constructor() {
    addIcons({ chevronBack, chevronForward });
  }

  async ionViewWillEnter() {
    const q = this.route.snapshot.queryParamMap;
    const numero = (k: string) => (q.get(k) && !Number.isNaN(Number(q.get(k))) ? Number(q.get(k)) : null);
    const [anno, mese] = [numero('anno'), numero('mese')];
    if (anno && mese && mese >= 1 && mese <= 12) { this.anno.set(anno); this.mese.set(mese); }
    if (q.has('dipendenteId')) this.dipendenteId.set(numero('dipendenteId'));
    if (q.has('clienteId')) this.clienteId.set(numero('clienteId'));
    if (q.has('intervento')) this.aperto.set(numero('intervento'));
    try {
      const [d, c] = await Promise.all([this.anagrafiche.dipendenti(), this.anagrafiche.clienti()]);
      this.dipendenti.set(d);
      this.clienti.set(c);
    } catch (e) {
      await this.avvisa(e);
    }
    await this.carica();
  }

  async sposta(mesi: number) {
    const d = new Date(this.anno(), this.mese() - 1 + mesi, 1);
    this.anno.set(d.getFullYear());
    this.mese.set(d.getMonth() + 1);
    await this.carica();
  }

  async filtra(imposta: () => void) {
    imposta();
    await this.carica();
  }

  espandi(id: number) { this.aperto.set(this.aperto() === id ? null : id); }

  /** Apre l'intervento nel modulo, in modalità amministratore. */
  correggi(id: number) { return this.router.navigate(['/mese', 'intervento', id]); }

  async carica() {
    this.pagina.set(1);
    await this.leggi(false);
  }

  async caricaAltri() {
    this.pagina.update((p) => p + 1);
    await this.leggi(true);
  }

  private async leggi(aggiungi: boolean) {
    const filtro = {
      anno: this.anno(), mese: this.mese(), dipendenteId: this.dipendenteId(), clienteId: this.clienteId(),
      anomalie: this.anomalie(), pagina: this.pagina(), perPagina: PER_PAGINA,
    };
    try {
      const p = await this.api.elenco(filtro);
      this.interventi.set(aggiungi ? [...this.interventi(), ...p.elementi] : p.elementi);
      this.totali.set(p.totali);
    } catch (e) {
      if (!aggiungi) { this.interventi.set([]); this.totali.set(null); }
      await this.avvisa(e);
    } finally {
      this.caricato.set(true);
    }
  }

  private async avvisa(e: unknown) {
    const t = await this.toast.create({ message: messaggioErroreApi(e), duration: 3000, color: 'danger' });
    await t.present();
  }
}

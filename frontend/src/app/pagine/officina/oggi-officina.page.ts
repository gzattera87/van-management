import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonItem, IonLabel, IonList, IonText, type ViewWillEnter } from '@ionic/angular';

import { AgendaService, type VoceAgenda } from '../../core/agenda.service';
import { CodaService, oreInCoda, type ElementoCodaAzienda } from '../../core/coda.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { ConnessioneService } from '../../core/connessione.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, oggiIso } from '../../core/formati';
import { OreService, etichettaCommessaOre, formatoMinuti, type CommessaPerOre, type OreRegistrata } from '../../core/ore.service';
import { etichettaGiorno, etichettaLavoro, spostaGiorni } from '../../core/pianificazione.service';
import { SincronizzazioneService } from '../../core/sincronizzazione.service';
import { MovimentiInCodaComponent } from '../../shared/movimenti-in-coda.component';

interface RigaOggi {
  chiave: string;
  titolo: string;
  dettaglio: string;
  minuti: number;
  stato: 'Inviata' | 'DaInviare' | 'DaCorreggere';
  errore: string | null;
  elemento: ElementoCodaAzienda | null;
}

/** Scheda "Oggi": le ore del giorno, con quelle ancora sul dispositivo, il totale e il pulsante per registrare. */
@Component({
  selector: 'app-oggi-officina',
  imports: [RouterLink, IonContent, IonList, IonItem, IonLabel, IonButton, IonBadge, IonText, MovimentiInCodaComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Oggi</h1>
      <p>{{ data() }}</p>
      @if (agenda().length) {
        <h2>In agenda</h2>
        <ion-list data-testid="agenda">
          @for (v of agenda(); track v.lavoroId) {
            <ion-item data-testid="agenda-voce">
              <ion-label class="ion-text-wrap">
                <h3>{{ titolo(v) }}</h3>
                <p>
                  {{ v.oraInizio ? v.oraInizio.slice(0, 5) + ' · ' : '' }}{{ formato(v.minuti) }} · {{ v.fase
                  }}{{ v.veicolo ? ' · ' + v.veicolo : '' }}
                </p>
                @if (v.note) {
                  <p>{{ v.note }}</p>
                }
                @if (v.registrati) {
                  <p data-testid="agenda-registrate">Registrate {{ formato(v.registrati) }}</p>
                }
              </ion-label>
              <ion-button
                slot="end"
                routerLink="/officina/registra"
                [queryParams]="{ lavoro: v.lavoroId, commessa: v.commessaId, fase: v.faseId, minuti: v.minuti }"
                data-testid="agenda-registra"
                >Registra</ion-button
              >
            </ion-item>
          }
        </ion-list>
      }
      @if (prossimi().length) {
        <details data-testid="agenda-prossimi">
          <summary>Prossimi giorni</summary>
          @for (v of prossimi(); track v.lavoroId) {
            <p>{{ giorno(v.data) }} · {{ titolo(v) }} · {{ v.fase }} · {{ formato(v.minuti) }}</p>
          }
        </details>
      }
      <p data-testid="totale-oggi">
        Totale: <strong>{{ totale() }}</strong>
      </p>
      <ion-button routerLink="/officina/registra" expand="block" data-testid="registra">Registra</ion-button>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <ion-list>
        @for (r of righe(); track r.chiave) {
          <ion-item data-testid="ore-oggi" [attr.data-stato]="r.stato">
            <ion-label class="ion-text-wrap">
              <h2>{{ r.titolo }}</h2>
              <p>{{ r.dettaglio }}</p>
              @if (r.errore) {
                <p><ion-text color="danger" data-testid="errore-coda">{{ r.errore }}</ion-text></p>
              }
              @if (r.elemento && r.stato === 'DaCorreggere') {
                <ion-button size="small" fill="outline" (click)="rinvia(r)" data-testid="rinvia">Reinvia</ion-button>
              }
              @if (r.elemento) {
                <ion-button size="small" fill="clear" color="danger" (click)="scarta(r)" data-testid="scarta">Scarta</ion-button>
              }
            </ion-label>
            <ion-badge slot="end" [color]="r.stato === 'Inviata' ? 'success' : r.stato === 'DaInviare' ? 'warning' : 'danger'">{{
              r.stato === 'Inviata' ? formato(r.minuti) : r.stato === 'DaInviare' ? 'Da inviare · ' + formato(r.minuti) : 'Da correggere'
            }}</ion-badge>
          </ion-item>
        }
      </ion-list>
      @if (caricato() && !righe().length) {
        <p data-testid="nessuna-ora">Nessuna ora registrata oggi.</p>
      }
      <app-movimenti-in-coda />
    </ion-content>
  `,
})
export class OggiOfficinaPage implements ViewWillEnter {
  private readonly ore = inject(OreService);
  private readonly sync = inject(SincronizzazioneService);
  private readonly codaServizio = inject(CodaService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly connessione = inject(ConnessioneService);
  private readonly agendaServizio = inject(AgendaService);

  private readonly voci = signal<VoceAgenda[]>([]);
  readonly agenda = computed(() => this.voci().filter((v) => v.data === this.giornoMostrato()));
  readonly prossimi = computed(() => this.voci().filter((v) => v.data > this.giornoMostrato()));
  /** Dal link di una notifica (`?data=`), altrimenti oggi. */
  private readonly giornoMostrato = signal(oggiIso());
  private readonly rotta = inject(ActivatedRoute);
  readonly titolo = etichettaLavoro;
  readonly giorno = etichettaGiorno;

  private readonly server = signal<OreRegistrata[]>([]);
  private readonly commesse = signal<CommessaPerOre[]>([]);
  readonly errore = signal('');
  readonly caricato = signal(false);
  readonly formato = formatoMinuti;
  readonly data = () => dataIt(oggiIso());

  readonly righe = signal<RigaOggi[]>([]);
  readonly totale = signal('0 min');

  constructor() {
    // Una registrazione accettata dal server sposta la riga dalla coda alle ore inviate.
    effect(() => {
      const inviati = this.codaServizio.inviati();
      const elementi = this.codaServizio.elementi();
      untracked(() => void this.dopoLaCoda(inviati, elementi));
    });
  }

  async ionViewWillEnter(): Promise<void> {
    this.errore.set('');
    const oggi = oggiIso();
    const chiesto = this.rotta.snapshot.queryParamMap.get('data');
    this.giornoMostrato.set(chiesto && chiesto >= oggi ? chiesto : oggi);
    void this.leggiAgenda();
    this.commesse.set((await this.sync.commesseLocali())?.commesse ?? []);
    this.server.set(await this.sync.oreLocali(oggi, oggi));
    await this.aggiorna(this.codaServizio.elementi());
    await this.leggiServer();
    await this.aggiorna(this.codaServizio.elementi());
    this.caricato.set(true);
  }

  private ultimiInviati = 0;

  /** Le prossime due settimane; senza rete vale l'ultima scaricata. */
  private async leggiAgenda(): Promise<void> {
    const dal = oggiIso();
    this.voci.set((await this.agendaServizio.locale()).filter((v) => v.data >= dal));
    if (!this.connessione.online()) return;
    const chiesto = this.giornoMostrato();
    const al = spostaGiorni(chiesto > dal ? chiesto : dal, 13);
    try {
      this.voci.set(await this.agendaServizio.scarica(dal, al));
    } catch {
      /* resta la copia sul dispositivo */
    }
  }

  /** Una registrazione accettata dal server: le ore di oggi si rileggono da lì. */
  private async dopoLaCoda(inviati: number, elementi: ElementoCodaAzienda[]): Promise<void> {
    if (inviati !== this.ultimiInviati) {
      this.ultimiInviati = inviati;
      await this.leggiServer();
    }
    await this.aggiorna(elementi);
  }

  private async leggiServer(): Promise<void> {
    if (!this.connessione.online()) return;
    const oggi = oggiIso();
    try {
      const righe = await this.ore.ore(oggi, oggi);
      await this.sync.salvaOre(oggi, oggi, righe);
      this.server.set(righe);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async rinvia(r: RigaOggi): Promise<void> {
    if (r.elemento) await this.codaServizio.rinvia(r.elemento.chiave);
  }

  async scarta(r: RigaOggi): Promise<void> {
    if (!r.elemento) return;
    try {
      await this.codaServizio.scarta(r.elemento.chiave);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private async aggiorna(elementi: ElementoCodaAzienda[]): Promise<void> {
    const oggi = oggiIso();
    if (!this.commesse().length) this.commesse.set((await this.sync.commesseLocali())?.commesse ?? []);
    const doveSono = (id: number | null) => this.commesse().find((c) => c.id === id);
    const accodate = elementi
      .filter(oreInCoda)
      .filter((e) => e.carico.data === oggi && e.aziendaId === this.azienda.aziendaId());
    const chiaviCoda = new Set(accodate.map((e) => e.chiave));
    const righe: RigaOggi[] = [
      ...this.server()
        .filter((o) => !o.chiaveClient || !chiaviCoda.has(o.chiaveClient))
        .map<RigaOggi>((o) => ({
          chiave: `s${o.id}`,
          titolo: etichettaCommessaOre(o),
          dettaglio: [o.faseDescrizione, o.note].filter(Boolean).join(' · '),
          minuti: o.minuti,
          stato: 'Inviata',
          errore: null,
          elemento: null,
        })),
      ...accodate.map<RigaOggi>((e) => {
        const c = doveSono(e.carico.commessaId);
        return {
          chiave: e.chiave,
          titolo: c ? `${c.numero}/${c.anno} · ${c.titolo}` : 'Attività interna',
          dettaglio: [c?.fasi.find((f) => f.id === e.carico.faseId)?.descrizione, e.carico.note].filter(Boolean).join(' · '),
          minuti: e.carico.minuti,
          stato: e.stato === 'DaCorreggere' ? 'DaCorreggere' : 'DaInviare',
          errore: e.errore,
          elemento: e,
        };
      }),
    ];
    this.righe.set(righe);
    this.totale.set(formatoMinuti(righe.filter((r) => r.stato !== 'DaCorreggere').reduce((s, r) => s + r.minuti, 0)));
  }
}

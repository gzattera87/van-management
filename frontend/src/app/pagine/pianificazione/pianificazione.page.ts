import { Component, computed, inject, signal, DestroyRef } from '@angular/core';
import { addIcons } from 'ionicons';
import { add, chevronBack, chevronForward } from 'ionicons/icons';
import {
  IonBadge, IonButton, IonButtons, IonChip, IonContent, IonFab, IonFabButton, IonHeader, IonIcon, IonItem, IonLabel,
  IonList, IonListHeader, IonNote, IonSelect, IonSelectOption, IonTitle, IonToolbar, ModalController, ToastController,
  ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, etichettaGiorno, oggiIso, oraBreve, spostaGiorni } from '../../core/formati';
import { AssegnazioneLavoro, LavoroPianificato } from '../../core/modelli';
import {
  giorniSettimana, lunediDi, perDipendente, perGiorno, PersonaGriglia, PianificazioneService,
} from '../../core/pianificazione.service';
import { ModaleLavoro } from './lavoro-pianificato.modal';

/** Sotto questa larghezza la griglia non ci sta: si passa all'elenco per giorno. */
const SCHERMO_LARGO = '(min-width: 900px)';

const STATI = {
  DaFare: { testo: 'Da fare', colore: 'primary' },
  Svolto: { testo: 'Svolto', colore: 'success' },
  NonSvolto: { testo: 'Non svolto', colore: 'danger' },
} as const;

/**
 * Pianificazione della settimana (Amministratore): griglia dipendenti × giorni su schermo largo, elenco per giorno sul
 * telefono, con lo stato di ogni assegnato; filtri per dipendente e cliente.
 */
@Component({
  selector: 'app-pianificazione',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonList, IonListHeader, IonItem, IonLabel,
    IonNote, IonChip, IonBadge, IonSelect, IonSelectOption, IonFab, IonFabButton,
  ],
  styles: `
    .filtri { display: flex; flex-wrap: wrap; }
    .filtri ion-item { flex: 1 1 200px; }
    ion-chip { margin: 4px 4px 0 0; }
    .annullato h2, .voce.annullato strong { text-decoration: line-through; }
    .griglia { overflow-x: auto; padding: 8px; }
    table { border-collapse: collapse; width: 100%; table-layout: fixed; min-width: 860px; }
    th, td { border: 1px solid var(--ion-color-light-shade); padding: 4px; vertical-align: top; text-align: left; }
    th:first-child { width: 130px; }
    .voce {
      display: block; width: 100%; text-align: left; margin-bottom: 4px; padding: 4px 6px; border: 0; border-radius: 6px;
      background: var(--ion-color-light); color: inherit; font: inherit; font-size: 0.8rem; cursor: pointer;
      border-left: 4px solid var(--ion-color-primary);
    }
    .voce.Svolto { border-left-color: var(--ion-color-success); }
    .voce.NonSvolto { border-left-color: var(--ion-color-danger); }
    .voce.annullato { border-left-color: var(--ion-color-medium); }
    td > ion-button { --padding-start: 4px; --padding-end: 4px; }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="sposta(-7)" aria-label="Settimana precedente" data-testid="settimana-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="settimana">{{ titolo() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(7)" aria-label="Settimana successiva" data-testid="settimana-successiva"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
          <ion-button (click)="questaSettimana()" data-testid="questa-settimana">Oggi</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <div class="filtri">
        <ion-item>
          <ion-select label="Dipendente" interface="action-sheet" [value]="dipendenteId()" (ionChange)="filtraDipendente($event.detail.value)" data-testid="filtro-dipendente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (p of persone(); track p.dipendenteId) { <ion-select-option [value]="p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-select-option> }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select label="Cliente" interface="action-sheet" [value]="clienteId()" (ionChange)="filtraCliente($event.detail.value)" data-testid="filtro-cliente">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (c of clienti(); track c.id) { <ion-select-option [value]="c.id">{{ c.nome }}</ion-select-option> }
          </ion-select>
        </ion-item>
      </div>

      @if (largo()) {
        <div class="griglia" data-testid="griglia">
          <table>
            <thead>
              <tr>
                <th>Dipendente</th>
                @for (g of giorni(); track g) { <th>{{ etichetta(g) }}</th> }
              </tr>
            </thead>
            <tbody>
              @for (r of righe(); track r.persona.dipendenteId) {
                <tr [attr.data-testid]="'riga-dipendente-' + r.persona.dipendenteId">
                  <th scope="row">{{ r.persona.nome }} {{ r.persona.cognome }}</th>
                  @for (c of r.celle; track c.data) {
                    <td>
                      @for (v of c.voci; track v.lavoro.id) {
                        <button type="button" class="voce" [class]="v.assegnazione.stato" [class.annullato]="v.lavoro.stato === 'Annullato'"
                          (click)="apri(v.lavoro)" data-testid="voce-griglia">
                          <strong>{{ v.lavoro.oraInizio ? ora(v.lavoro.oraInizio) + ' · ' : '' }}{{ v.lavoro.clienteNome }}</strong><br />
                          {{ v.lavoro.indirizzoEtichetta ?? v.lavoro.indirizzo }}<br />
                          {{ descriviStato(v.lavoro, v.assegnazione) }}
                        </button>
                      }
                      <ion-button fill="clear" size="small" aria-label="Pianifica" (click)="nuovo(c.data, r.persona.dipendenteId)"><ion-icon slot="icon-only" name="add" /></ion-button>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <ion-list lines="full">
          @for (g of elenco(); track g.data) {
            <ion-list-header data-testid="giorno-pianificazione">
              <ion-label>{{ etichetta(g.data) }}</ion-label>
              <ion-button fill="clear" (click)="nuovo(g.data)" [attr.aria-label]="'Pianifica ' + etichetta(g.data)"><ion-icon slot="icon-only" name="add" /></ion-button>
            </ion-list-header>
            @for (l of g.lavori; track l.id) {
              <ion-item button (click)="apri(l)" [class.annullato]="l.stato === 'Annullato'" data-testid="voce-lavoro">
                <ion-label class="ion-text-wrap">
                  <h2>{{ l.oraInizio ? ora(l.oraInizio) + ' · ' : '' }}{{ l.clienteNome }}{{ l.indirizzoEtichetta ? ' · ' + l.indirizzoEtichetta : '' }}</h2>
                  <p>{{ l.indirizzo }}</p>
                  @if (l.stato === 'Annullato') { <ion-badge color="medium">Annullato</ion-badge> }
                  @for (a of l.dipendenti; track a.dipendenteId) {
                    <ion-chip [color]="colore(l, a)" [attr.data-testid]="'stato-' + a.dipendenteId">{{ a.nome }} · {{ descriviStato(l, a) }}</ion-chip>
                  }
                </ion-label>
              </ion-item>
            } @empty {
              <ion-item lines="none"><ion-note>Nessun lavoro</ion-note></ion-item>
            }
          }
        </ion-list>
      }

      <ion-fab slot="fixed" vertical="bottom" horizontal="end">
        <ion-fab-button (click)="nuovo()" aria-label="Nuovo lavoro" data-testid="nuovo-lavoro"><ion-icon name="add" /></ion-fab-button>
      </ion-fab>
    </ion-content>`,
})
export class PianificazionePage implements ViewWillEnter {
  private readonly api = inject(PianificazioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly lunedi = signal(lunediDi(oggiIso()));
  readonly lavori = signal<LavoroPianificato[]>([]);
  readonly dipendenteId = signal<number | null>(null);
  readonly clienteId = signal<number | null>(null);
  readonly persone = signal<PersonaGriglia[]>([]);
  readonly largo = signal(false);
  readonly ora = oraBreve;
  readonly etichetta = etichettaGiorno;

  readonly clienti = computed(() => this.clientiSrv.clienti() ?? []);
  readonly giorni = computed(() => giorniSettimana(this.lunedi()));
  readonly titolo = computed(() => `${dataIt(this.lunedi()).slice(0, 5)} – ${dataIt(spostaGiorni(this.lunedi(), 6)).slice(0, 5)}`);
  readonly elenco = computed(() => perGiorno(this.lavori(), this.giorni()));
  readonly righe = computed(() => perDipendente(this.lavori(), this.persone(), this.giorni(), this.dipendenteId()));

  constructor() {
    addIcons({ add, chevronBack, chevronForward });
    const media = window.matchMedia?.(SCHERMO_LARGO);
    if (!media) return;
    const aggiorna = () => this.largo.set(media.matches);
    aggiorna();
    media.addEventListener('change', aggiorna);
    inject(DestroyRef).onDestroy(() => media.removeEventListener('change', aggiorna));
  }

  ionViewWillEnter() {
    // Filtri e anagrafiche sono dell'azienda corrente, che può essere cambiata.
    this.dipendenteId.set(null);
    this.clienteId.set(null);
    void this.caricaAnagrafiche();
    return this.carica();
  }

  private async caricaAnagrafiche() {
    try {
      const [dipendenti] = await Promise.all([this.anagrafiche.dipendenti(), this.clientiSrv.carica()]);
      this.persone.set(dipendenti.filter((d) => d.attivo && d.registraOre)
        .map((d) => ({ dipendenteId: d.id, nome: d.nome, cognome: d.cognome })));
    } catch {
      this.persone.set([]); // restano le persone che compaiono nei lavori
    }
  }

  /** Numero dell'ultima richiesta: le risposte (e gli errori) delle precedenti si ignorano. */
  private ultima = 0;

  async carica() {
    const lunedi = this.lunedi();
    const n = ++this.ultima;
    try {
      const lavori = await this.api.elenco(lunedi, spostaGiorni(lunedi, 6), { dipendenteId: this.dipendenteId(), clienteId: this.clienteId() });
      if (n === this.ultima) this.lavori.set(lavori);
    } catch (e) {
      if (n !== this.ultima) return;
      this.lavori.set([]);
      await this.avvisa(messaggioErroreApi(e), 'danger');
    }
  }

  sposta(giorni: number) {
    this.lunedi.update((l) => spostaGiorni(l, giorni));
    return this.carica();
  }

  questaSettimana() {
    this.lunedi.set(lunediDi(oggiIso()));
    return this.carica();
  }

  filtraDipendente(id: number | null) {
    this.dipendenteId.set(id);
    return this.carica();
  }

  filtraCliente(id: number | null) {
    this.clienteId.set(id);
    return this.carica();
  }

  descriviStato(l: LavoroPianificato, a: AssegnazioneLavoro) {
    const stato = l.stato === 'Annullato' ? 'Annullato' : STATI[a.stato].testo;
    return a.assente ? `${stato} · Assente` : stato;
  }

  colore(l: LavoroPianificato, a: AssegnazioneLavoro) {
    if (l.stato === 'Annullato') return 'medium';
    return a.assente && a.stato !== 'Svolto' ? 'warning' : STATI[a.stato].colore;
  }

  /** Nella settimana mostrata si propone oggi, altrimenti il suo lunedì. */
  nuovo(data?: string, dipendenteId: number | null = null) {
    const oggi = oggiIso();
    const proposta = data ?? (this.giorni().includes(oggi) ? oggi : this.lunedi());
    return this.modulo({ dataIniziale: proposta, dipendenteIniziale: dipendenteId });
  }

  apri(lavoro: LavoroPianificato) { return this.modulo({ lavoro }); }

  private async modulo(componentProps: Record<string, unknown>) {
    const m = await this.modal.create({ component: ModaleLavoro, componentProps });
    await m.present();
    const { data, role } = await m.onWillDismiss<string>();
    if (role !== 'salvato') return;
    await this.avvisa(data ?? 'Salvato', 'success');
    await this.carica();
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color, position: 'top' });
    await t.present();
  }
}

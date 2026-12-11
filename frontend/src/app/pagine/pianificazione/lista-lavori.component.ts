import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import {
  IonBadge, IonItem, IonLabel, IonList, IonNote, IonSelect, IonSelectOption, ModalController, ToastController,
} from '@ionic/angular';
import { ClientiService } from '../../core/clienti.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, durata } from '../../core/formati';
import { LavoroDaFare, StatoLavoroDaFare } from '../../core/modelli';
import { PersonaGriglia, PianificazioneService } from '../../core/pianificazione.service';
import { IndicatoreOccupazioneComponent } from './indicatore-occupazione.component';
import { ModaleLavoroDaFare } from './lavoro-da-fare.modal';

type FiltroStato = 'aperte' | 'parziali' | 'chiuse' | 'tutte';

const STATI: Record<StatoLavoroDaFare, { testo: string; colore: string }> = {
  DaPianificare: { testo: 'Da pianificare', colore: 'primary' },
  InParte: { testo: 'In parte pianificato', colore: 'warning' },
  Pianificato: { testo: 'Pianificato', colore: 'success' },
  Chiuso: { testo: 'Chiuso', colore: 'medium' },
  Parziale: { testo: 'Parziale', colore: 'tertiary' },
};

/**
 * Lista dei lavori da fare, per scadenza (l'ordine è quello dell'API), con l'avanzamento "pianificate/stima" e i filtri
 * per stato, cliente e dipendente preferito.
 */
@Component({
  selector: 'app-lista-lavori',
  imports: [IonList, IonItem, IonLabel, IonNote, IonBadge, IonSelect, IonSelectOption, IndicatoreOccupazioneComponent],
  styles: `
    .filtri { display: flex; flex-wrap: wrap; }
    .filtri ion-item { flex: 1 1 200px; }
    app-occupazione { max-width: 260px; margin-top: 6px; }
    ion-badge { margin: 6px 6px 0 0; }
    ion-list { padding-bottom: 80px; }
  `,
  template: `
    <div class="filtri">
      <ion-item>
        <ion-select label="Stato" interface="action-sheet" [value]="stato()" (ionChange)="filtraStato($event.detail.value)" data-testid="lista-filtro-stato">
          <ion-select-option value="aperte">Aperte</ion-select-option>
          <ion-select-option value="parziali">Parziali</ion-select-option>
          <ion-select-option value="chiuse">Chiuse</ion-select-option>
          <ion-select-option value="tutte">Tutte</ion-select-option>
        </ion-select>
      </ion-item>
      <ion-item>
        <ion-select label="Cliente" interface="action-sheet" [value]="clienteId()" (ionChange)="filtraCliente($event.detail.value)" data-testid="lista-filtro-cliente">
          <ion-select-option [value]="null">Tutti</ion-select-option>
          @for (c of clienti(); track c.id) { <ion-select-option [value]="c.id">{{ c.nome }}</ion-select-option> }
        </ion-select>
      </ion-item>
      <ion-item>
        <ion-select label="Preferito" interface="action-sheet" [value]="dipendenteId()" (ionChange)="filtraPreferito($event.detail.value)" data-testid="lista-filtro-preferito">
          <ion-select-option [value]="null">Tutti</ion-select-option>
          @for (p of persone(); track p.dipendenteId) { <ion-select-option [value]="p.dipendenteId">{{ p.nome }} {{ p.cognome }}</ion-select-option> }
        </ion-select>
      </ion-item>
    </div>

    <ion-list lines="full">
      @for (v of voci(); track v.id) {
        <ion-item button (click)="apri(v)" data-testid="voce-lista">
          <ion-label class="ion-text-wrap">
            <h2>{{ v.descrizione }}</h2>
            <p>{{ v.clienteNome }}{{ v.indirizzoEtichetta ? ' · ' + v.indirizzoEtichetta : '' }} · {{ v.indirizzo }}</p>
            <p>{{ dettagli(v) }}</p>
            <app-occupazione nome="Ore registrate e pianificate" [registrati]="v.minutiRegistrati" [minuti]="v.minutiPianificati" [capienza]="v.stimaMinuti" [stima]="v.stima" />
            <ion-badge [color]="stati[v.stato].colore" data-testid="voce-stato">{{ v.chiusuraAutomatica ? 'Chiusa · ore registrate' : stati[v.stato].testo }}</ion-badge>
            @if (v.scaduta) { <ion-badge color="danger" data-testid="voce-scaduta">Scaduta</ion-badge> }
            @if (v.minutiOltre) {
              <ion-badge color="danger" data-testid="voce-oltre">{{ durata(v.minutiOltre) }} oltre la stima</ion-badge>
            } @else if (v.minutiResidui && !v.chiusuraAutomatica) {
              <ion-note data-testid="voce-residuo">{{ durata(v.minutiResidui) }} da pianificare</ion-note>
            }
          </ion-label>
        </ion-item>
      } @empty {
        <ion-item lines="none"><ion-note data-testid="lista-vuota">{{ caricata() ? 'Nessun lavoro in lista' : 'Caricamento…' }}</ion-note></ion-item>
      }
    </ion-list>`,
})
export class ListaLavoriComponent implements OnInit {
  private readonly api = inject(PianificazioneService);
  private readonly clientiSrv = inject(ClientiService);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly persone = input<PersonaGriglia[]>([]);
  readonly stati = STATI;
  readonly durata = durata;
  readonly stato = signal<FiltroStato>('aperte');
  readonly clienteId = signal<number | null>(null);
  readonly dipendenteId = signal<number | null>(null);
  readonly voci = signal<LavoroDaFare[]>([]);
  readonly caricata = signal(false);
  readonly clienti = computed(() => this.clientiSrv.clienti() ?? []);

  /** Numero dell'ultima richiesta: le risposte delle precedenti si ignorano. */
  private ultima = 0;

  ngOnInit() { void this.carica(); }

  /** Al rientro nella schermata: i filtri sono dell'azienda corrente, che può essere cambiata. */
  ricarica() {
    this.clienteId.set(null);
    this.dipendenteId.set(null);
    return this.carica();
  }

  async carica(): Promise<void> {
    const n = ++this.ultima;
    try {
      const voci = await this.api.voci({ stato: this.stato(), clienteId: this.clienteId(), dipendenteId: this.dipendenteId() });
      if (n !== this.ultima) return;
      this.voci.set(voci);
    } catch (e) {
      if (n !== this.ultima) return;
      this.voci.set([]);
      await this.avvisa(messaggioErroreApi(e), 'danger');
    }
    this.caricata.set(true);
  }

  filtraStato(stato: FiltroStato) {
    this.stato.set(stato);
    return this.carica();
  }

  filtraCliente(id: number | null) {
    this.clienteId.set(id);
    return this.carica();
  }

  filtraPreferito(id: number | null) {
    this.dipendenteId.set(id);
    return this.carica();
  }

  /** Preferito, date e stima in una riga. */
  dettagli(v: LavoroDaFare): string {
    return [
      v.tipoAttivitaNome,
      v.dipendentePreferitoNome && `Preferito: ${v.dipendentePreferitoNome}`,
      v.nonPrimaDel && `non prima del ${dataIt(v.nonPrimaDel)}`,
      v.entroIl && `entro il ${dataIt(v.entroIl)}`,
      `stima ${durata(v.stimaMinuti)}`,
    ].filter(Boolean).join(' · ');
  }

  nuova() { return this.modulo(); }
  apri(voce: LavoroDaFare) { return this.modulo(voce); }

  private async modulo(voce?: LavoroDaFare) {
    const m = await this.modal.create({ component: ModaleLavoroDaFare, componentProps: { voce } });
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

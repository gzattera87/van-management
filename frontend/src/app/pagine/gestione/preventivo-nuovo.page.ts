import { Component, afterNextRender, inject, signal, ElementRef, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { IonButton, IonContent, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { ListiniService } from '../../core/listini.service';
import { PagamentiService, proposto } from '../../core/pagamenti.service';
import { PreventiviService } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { SceltaPagamentoComponent } from '../../shared/scelta-pagamento.component';
import { Scheda } from '../../shared/scheda';

/** Primo passo: cliente e oggetto. Le righe si scrivono nell'editor. */
@Component({
  selector: 'app-preventivo-nuovo',
  imports: [
    FormsModule,
    IonContent,
    IonButton,
    IonText,
    CampoRicercaComponent,
    SceltaListinoComponent,
    SceltaPagamentoComponent,
  ],
  template: `
    <ion-content class="ion-padding">
      <h1>{{ rapido() ? 'Nuovo preventivo rapido' : 'Nuovo preventivo' }}</h1>
      <form class="controlli" (ngSubmit)="crea()">
        <app-campo-ricerca
          etichetta="Cliente o potenziale"
          name="cliente"
          [cerca]="cercaCliente"
          [primaAttiva]="true"
          [ngModel]="cliente()"
          (scelta)="scegliCliente($event)"
          data-testid="campo-cliente"
        />
        <label>
          Oggetto
          <input
            name="oggetto"
            maxlength="200"
            [(ngModel)]="oggetto"
            (keydown.enter)="$event.preventDefault(); crea()"
            data-testid="campo-oggetto"
          />
        </label>
        <label>
          Veicolo (facoltativo)
          <select name="veicolo" [(ngModel)]="veicoloId" data-testid="campo-veicolo">
            <option [ngValue]="null">Nessuno</option>
            @for (v of veicoli(); track v.id) {
              <option [ngValue]="v.id">{{ v.marca }} {{ v.modello }} {{ v.targa ?? v.telaio }}</option>
            }
          </select>
        </label>
        <app-scelta-listino [valore]="listinoId()" (cambiato)="scegliListino($event)" />
        <app-scelta-pagamento
          vuoto="Proposta automatica"
          [condizioneId]="condizioneId()"
          [modalitaId]="modalitaId()"
          (condizioneCambiata)="scegliCondizione($event)"
          (modalitaCambiata)="scegliModalita($event)"
        />
        <label class="riga">
          <input type="checkbox" name="rapido" [ngModel]="rapido()" (ngModelChange)="rapido.set($event)" />
          Rapido, senza sezioni
        </label>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        <ion-button type="submit" [disabled]="inCorso()" data-testid="crea">Crea e scrivi le righe</ion-button>
      </form>
    </ion-content>
  `,
  styles: `
    form {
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
  `,
})
export class PreventivoNuovoPage extends Scheda implements OnInit {
  private readonly api = inject(PreventiviService);
  private readonly soggetti = inject(SoggettiService);
  private readonly listini = inject(ListiniService);
  private readonly pagamenti = inject(PagamentiService);
  private readonly apiVeicoli = inject(VeicoliService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly cliente = signal<Voce | null>(null);
  readonly veicoli = signal<Veicolo[]>([]);
  readonly rapido = signal(false);
  readonly listinoId = signal<number | null>(null);
  /** Veicoli e listino del cliente scelto: si aspettano prima di creare. */
  private caricamento: Promise<unknown> = Promise.resolve();
  private creando = false;
  private sceltoAMano = false;
  readonly condizioneId = signal<number | null>(null);
  readonly modalitaId = signal<number | null>(null);
  private condizioneAMano = false;
  private modalitaAMano = false;
  oggetto = '';
  veicoloId: number | null = null;

  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.api.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  constructor() {
    super();
    const pagina = inject<ElementRef<HTMLElement>>(ElementRef);
    afterNextRender(() =>
      // Aspetta la fine della transizione di pagina di Ionic.
      setTimeout(() => pagina.nativeElement.querySelector<HTMLInputElement>('app-campo-ricerca input')?.focus(), 350),
    );
  }

  async ngOnInit(): Promise<void> {
    const p = this.route.snapshot.queryParamMap;
    this.rapido.set(p.get('rapido') === '1');
    const soggettoId = Number(p.get('soggettoId'));
    const veicoloId = Number(p.get('veicoloId')) || null;
    if (!soggettoId) return;
    await this.esegui(async () => {
      const s = await this.soggetti.soggetto(soggettoId);
      await this.scegliCliente({ id: s.id, etichetta: s.nomeCompleto });
      this.veicoloId = veicoloId;
    });
  }

  async scegliCliente(v: Voce | null): Promise<void> {
    this.cliente.set(v);
    this.veicoloId = null;
    this.veicoli.set([]);
    this.listinoId.set(null);
    this.sceltoAMano = false;
    this.condizioneId.set(null);
    this.modalitaId.set(null);
    this.condizioneAMano = false;
    this.modalitaAMano = false;
    if (!v) return;
    this.caricamento = Promise.all([
      this.proponiListino(v.id),
      this.proponiPagamento(v.id),
      this.esegui(async () => this.veicoli.set(await this.apiVeicoli.delSoggetto(v.id))),
    ]);
    await this.caricamento;
  }

  scegliListino(listinoId: number | null): void {
    this.sceltoAMano = true;
    this.listinoId.set(listinoId);
  }

  scegliCondizione(id: number | null): void {
    this.condizioneAMano = true;
    this.condizioneId.set(id);
  }

  scegliModalita(id: number | null): void {
    this.modalitaAMano = true;
    this.modalitaId.set(id);
  }

  private async proponiPagamento(soggettoId: number): Promise<void> {
    try {
      const [s, condizioni, modalita] = await Promise.all([
        this.soggetti.soggetto(soggettoId),
        this.pagamenti.tutteLeCondizioni(),
        this.pagamenti.tutteLeModalita(),
      ]);
      if (this.cliente()?.id !== soggettoId) return;
      if (!this.condizioneAMano) this.condizioneId.set(proposto(condizioni, s.condizioneVenditaId));
      if (!this.modalitaAMano) this.modalitaId.set(proposto(modalita, s.modalitaVenditaId));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private async proponiListino(soggettoId: number): Promise<void> {
    try {
      const proposto = await this.listini.proposto((await this.soggetti.soggetto(soggettoId)).listinoId);
      if (this.cliente()?.id === soggettoId && !this.sceltoAMano) this.listinoId.set(proposto);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async crea(): Promise<void> {
    // Un secondo Invio non crea un doppione.
    if (this.creando) return;
    const cliente = this.cliente();
    if (!cliente || !this.oggetto.trim()) {
      this.errore.set('Scegli il cliente e indica l’oggetto');
      return;
    }
    this.creando = true;
    // Invio premuto mentre il cliente si sta ancora caricando: si aspetta, non si ignora.
    await this.caricamento;
    await this.esegui(async () => {
      const p = await this.api.crea({
        soggettoId: cliente.id,
        oggetto: this.oggetto.trim(),
        veicoloId: this.veicoloId,
        data: null,
        validoFino: null,
        rapido: this.rapido(),
        scontoPercento: 0,
        condizioniPagamento: null,
        note: null,
        noteInterne: null,
        sezioni: [],
        listinoId: this.listinoId(),
        condizionePagamentoId: this.condizioneId(),
        modalitaPagamentoId: this.modalitaId(),
      });
      await this.router.navigate(['/gestione/preventivi', p.id], { replaceUrl: true });
    });
    this.creando = false;
  }
}

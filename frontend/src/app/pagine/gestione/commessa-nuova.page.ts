import { Component, ElementRef, afterNextRender, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { IonButton, IonContent, IonText } from '@ionic/angular';

import { CommesseService } from '../../core/commesse.service';
import { messaggioErroreApi } from '../../core/errori';
import { ListiniService } from '../../core/listini.service';
import { PreventiviService } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { Scheda } from '../../shared/scheda';

/** Intervento di manutenzione senza preventivo: bastano cliente, veicolo e titolo. */
@Component({
  selector: 'app-commessa-nuova',
  imports: [FormsModule, IonContent, IonButton, IonText, CampoRicercaComponent, SceltaListinoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Nuovo intervento</h1>
      <form class="controlli" (ngSubmit)="crea()">
        <app-campo-ricerca
          etichetta="Cliente"
          name="cliente"
          [cerca]="cercaCliente"
          [primaAttiva]="true"
          [ngModel]="cliente()"
          (scelta)="scegliCliente($event)"
          data-testid="campo-cliente"
        />
        <label>
          Veicolo
          <select name="veicolo" [(ngModel)]="veicoloId" data-testid="campo-veicolo">
            <option [ngValue]="null">Da indicare</option>
            @for (v of veicoli(); track v.id) {
              <option [ngValue]="v.id">{{ v.marca }} {{ v.modello }} {{ v.targa ?? v.telaio }}</option>
            }
          </select>
        </label>
        <label>
          Titolo
          <input name="titolo" maxlength="200" [(ngModel)]="titolo" data-testid="campo-titolo" />
        </label>
        <app-scelta-listino [valore]="listinoId()" (cambiato)="scegliListino($event)" />
        <label>
          Arrivo previsto
          <input type="date" name="arrivo" [(ngModel)]="arrivoPrevisto" />
        </label>
        <label>
          Consegna prevista
          <input type="date" name="consegna" [(ngModel)]="consegnaPrevista" />
        </label>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        <ion-button type="submit" [disabled]="inCorso()" data-testid="crea">Apri la commessa</ion-button>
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
  `,
})
export class CommessaNuovaPage extends Scheda implements OnInit {
  private readonly api = inject(CommesseService);
  private readonly apiPreventivi = inject(PreventiviService);
  private readonly soggetti = inject(SoggettiService);
  private readonly listini = inject(ListiniService);
  private readonly apiVeicoli = inject(VeicoliService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly cliente = signal<Voce | null>(null);
  readonly veicoli = signal<Veicolo[]>([]);
  readonly listinoId = signal<number | null>(null);
  /** La proposta del listino del cliente: si aspetta prima di creare. */
  private proposta = Promise.resolve();
  private sceltoAMano = false;
  titolo = '';
  veicoloId: number | null = null;
  arrivoPrevisto = '';
  consegnaPrevista = '';

  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.apiPreventivi.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  constructor() {
    super();
    const pagina = inject<ElementRef<HTMLElement>>(ElementRef);
    afterNextRender(() =>
      setTimeout(() => pagina.nativeElement.querySelector<HTMLInputElement>('app-campo-ricerca input')?.focus(), 350),
    );
  }

  async ngOnInit(): Promise<void> {
    const p = this.route.snapshot.queryParamMap;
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
    if (!v) return;
    this.proposta = this.proponiListino(v.id);
    await this.esegui(async () => this.veicoli.set(await this.apiVeicoli.delSoggetto(v.id)));
    await this.proposta;
  }

  scegliListino(listinoId: number | null): void {
    this.sceltoAMano = true;
    this.listinoId.set(listinoId);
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
    const cliente = this.cliente();
    if (!cliente || !this.titolo.trim()) {
      this.errore.set('Scegli il cliente e indica il titolo');
      return;
    }
    if (this.inCorso()) return;
    await this.esegui(async () => {
      await this.proposta;
      const c = await this.api.apri({
        tipo: 'Intervento',
        soggettoId: cliente.id,
        veicoloId: this.veicoloId,
        titolo: this.titolo.trim(),
        arrivoPrevisto: this.arrivoPrevisto || null,
        consegnaPrevista: this.consegnaPrevista || null,
        listinoId: this.listinoId(),
      });
      await this.router.navigate(['/gestione/commesse', c.id], { replaceUrl: true });
    });
  }
}

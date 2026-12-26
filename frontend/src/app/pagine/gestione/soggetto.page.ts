import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonList,
  IonSelect,
  IonSelectOption,
  IonText,
  IonTextarea,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import {
  FORME,
  SoggettiService,
  soggettoEsistente,
  soggettoVuoto,
  type Soggetto,
  type SoggettoInput,
  type SoggettoSimile,
} from '../../core/soggetti.service';
import { SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { SceltaPagamentoComponent } from '../../shared/scelta-pagamento.component';
import { Scheda } from '../../shared/scheda';
import { SoggettiSimiliComponent } from '../../shared/soggetti-simili.component';

import { CommesseCollegateComponent } from './commesse-collegate.component';
import { ContattiSoggettoComponent } from './contatti-soggetto.component';
import { DiarioSoggettoComponent } from './diario-soggetto.component';
import { OrdiniFornitoreComponent } from './ordini-fornitore.component';
import { PreventiviCollegatiComponent } from './preventivi-collegati.component';
import { StatoPagamentiComponent } from './stato-pagamenti.component';
import { VeicoliSoggettoComponent } from './veicoli-soggetto.component';

@Component({
  selector: 'app-soggetto',
  imports: [
    FormsModule,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonInput,
    IonTextarea,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonButton,
    IonText,
    SceltaListinoComponent,
    SceltaPagamentoComponent,
    SoggettiSimiliComponent,
    ContattiSoggettoComponent,
    DiarioSoggettoComponent,
    VeicoliSoggettoComponent,
    OrdiniFornitoreComponent,
    StatoPagamentiComponent,
    PreventiviCollegatiComponent,
    CommesseCollegateComponent,
  ],
  styles: `
    fieldset {
      max-width: 520px;
      margin: 12px 0;
    }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/gestione/soggetti" text="Elenco" /></ion-buttons>
        <ion-title>{{ soggetto()?.nomeCompleto ?? 'Nuovo soggetto' }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (esistente(); as id) {
        <ion-button size="small" fill="outline" [routerLink]="['/gestione/soggetti', id]" data-testid="apri-esistente">
          Apri il soggetto esistente
        </ion-button>
      }
      @if (form(); as f) {
        @if (soggetto(); as s) {
          @if (s.statoCliente !== 'Cliente') {
            <ion-button fill="outline" [disabled]="inCorso()" (click)="diventaCliente()" data-testid="diventa-cliente">
              Diventa cliente
            </ion-button>
          }
        }
        <form (ngSubmit)="salva(f, false)">
          <ion-list lines="full">
            <ion-item>
              <ion-select
                label="Forma"
                name="forma"
                interface="popover"
                [(ngModel)]="f.forma"
                data-testid="campo-forma"
              >
                @for (v of forme; track v) {
                  <ion-select-option [value]="v">{{ v }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-select
                label="Come cliente"
                name="statoCliente"
                interface="popover"
                [(ngModel)]="f.statoCliente"
                data-testid="campo-stato"
              >
                <ion-select-option [value]="null">No</ion-select-option>
                <ion-select-option value="Potenziale">Potenziale</ion-select-option>
                <ion-select-option value="Cliente">Cliente</ion-select-option>
              </ion-select>
            </ion-item>
            @if (f.statoCliente) {
              <ion-item>
                <app-scelta-listino [valore]="f.listinoId" (cambiato)="f.listinoId = $event" />
              </ion-item>
            }
            <ion-item>
              <ion-toggle name="fornitore" [(ngModel)]="f.fornitore" data-testid="campo-fornitore"
                >Fornitore</ion-toggle
              >
            </ion-item>

            @if (f.forma === 'Privato') {
              <ion-item>
                <ion-input
                  label="Nome"
                  labelPlacement="floating"
                  name="nome"
                  maxlength="60"
                  [(ngModel)]="f.nome"
                  data-testid="campo-nome"
                />
              </ion-item>
              <ion-item>
                <ion-input
                  label="Cognome"
                  labelPlacement="floating"
                  name="cognome"
                  maxlength="60"
                  [(ngModel)]="f.cognome"
                  data-testid="campo-cognome"
                />
              </ion-item>
            } @else {
              <ion-item>
                <ion-input
                  label="Denominazione"
                  labelPlacement="floating"
                  name="denominazione"
                  maxlength="120"
                  [(ngModel)]="f.denominazione"
                  data-testid="campo-denominazione"
                />
              </ion-item>
            }
            <ion-item>
              <ion-input
                label="Telefono"
                labelPlacement="floating"
                name="telefono"
                type="tel"
                [(ngModel)]="f.telefono"
                data-testid="campo-telefono"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Email"
                labelPlacement="floating"
                name="email"
                type="email"
                [(ngModel)]="f.email"
                data-testid="campo-email"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Come ci ha conosciuto"
                labelPlacement="floating"
                name="origine"
                maxlength="60"
                [(ngModel)]="f.origine"
              />
            </ion-item>

            <ion-item>
              <ion-input
                label="Partita IVA"
                labelPlacement="floating"
                name="partitaIva"
                [(ngModel)]="f.partitaIva"
                data-testid="campo-partita-iva"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Paese (sigla)"
                labelPlacement="floating"
                name="idPaese"
                maxlength="2"
                [(ngModel)]="f.idPaese"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Codice fiscale"
                labelPlacement="floating"
                name="codiceFiscale"
                maxlength="16"
                [(ngModel)]="f.codiceFiscale"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Codice SDI"
                labelPlacement="floating"
                name="codiceSdi"
                maxlength="7"
                [(ngModel)]="f.codiceSdi"
              />
            </ion-item>
            <ion-item>
              <ion-input label="PEC" labelPlacement="floating" name="pec" type="email" [(ngModel)]="f.pec" />
            </ion-item>

            <ion-item>
              <ion-input label="Via e numero" labelPlacement="floating" name="via" [(ngModel)]="f.via" />
            </ion-item>
            <ion-item>
              <ion-input label="CAP" labelPlacement="floating" name="cap" maxlength="10" [(ngModel)]="f.cap" />
            </ion-item>
            <ion-item>
              <ion-input label="Comune" labelPlacement="floating" name="comune" [(ngModel)]="f.comune" />
            </ion-item>
            <ion-item>
              <ion-input
                label="Provincia"
                labelPlacement="floating"
                name="provincia"
                maxlength="2"
                [(ngModel)]="f.provincia"
              />
            </ion-item>
            <ion-item>
              <ion-toggle name="consegnaDiversa" [(ngModel)]="f.consegnaDiversa"
                >Indirizzo di consegna diverso</ion-toggle
              >
            </ion-item>
            @if (f.consegnaDiversa) {
              <ion-item>
                <ion-input
                  label="Via di consegna"
                  labelPlacement="floating"
                  name="consegnaVia"
                  [(ngModel)]="f.consegnaVia"
                />
              </ion-item>
              <ion-item>
                <ion-input
                  label="CAP di consegna"
                  labelPlacement="floating"
                  name="consegnaCap"
                  maxlength="10"
                  [(ngModel)]="f.consegnaCap"
                />
              </ion-item>
              <ion-item>
                <ion-input
                  label="Comune di consegna"
                  labelPlacement="floating"
                  name="consegnaComune"
                  [(ngModel)]="f.consegnaComune"
                />
              </ion-item>
              <ion-item>
                <ion-input
                  label="Provincia di consegna"
                  labelPlacement="floating"
                  name="consegnaProvincia"
                  maxlength="2"
                  [(ngModel)]="f.consegnaProvincia"
                />
              </ion-item>
            }
            <ion-item>
              <ion-textarea
                label="Note"
                labelPlacement="floating"
                name="note"
                maxlength="2000"
                [autoGrow]="true"
                [(ngModel)]="f.note"
              />
            </ion-item>
            @if (soggetto()) {
              <ion-item><ion-toggle name="attivo" [(ngModel)]="f.attivo">Attivo</ion-toggle></ion-item>
            }
          </ion-list>

          @if (f.statoCliente) {
            <fieldset data-testid="pagamento-vendita">
              <legend>Vendita</legend>
              <app-scelta-pagamento
                prefisso="vendita-"
                vuoto="Predefinita dell’azienda"
                [annullabile]="true"
                [condizioneId]="f.condizioneVenditaId"
                [modalitaId]="f.modalitaVenditaId"
                (condizioneCambiata)="f.condizioneVenditaId = $event"
                (modalitaCambiata)="f.modalitaVenditaId = $event"
              />
            </fieldset>
          }
          @if (f.fornitore) {
            <fieldset data-testid="pagamento-acquisto">
              <legend>Acquisto</legend>
              <app-scelta-pagamento
                prefisso="acquisto-"
                vuoto="Nessuna"
                [annullabile]="true"
                [condizioneId]="f.condizioneAcquistoId"
                [modalitaId]="f.modalitaAcquistoId"
                (condizioneCambiata)="f.condizioneAcquistoId = $event"
                (modalitaCambiata)="f.modalitaAcquistoId = $event"
              />
            </fieldset>
          }

          @if (simili().length) {
            <app-soggetti-simili [simili]="simili()" (prosegui)="salva(f, true)" />
          }
          <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          @if (soggetto()) {
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
              Elimina
            </ion-button>
          }
        </form>
      }
      @if (soggetto(); as s) {
        @for (id of [s.id]; track id) {
          <app-diario-soggetto [soggetto]="s" (aggiornato)="prossimoAggiornato($event)" />
          <app-contatti-soggetto [soggettoId]="id" />
          <app-veicoli-soggetto [soggettoId]="id" [nome]="s.nomeCompleto" />
          <app-stato-pagamenti [soggettoId]="id" />
          @if (s.fornitore) {
            <app-ordini-fornitore [soggettoId]="id" />
          }
          @if (s.statoCliente) {
            <app-preventivi-collegati [soggettoId]="id" />
            <app-commesse-collegate [soggettoId]="id" />
          }
        }
      }
    </ion-content>
  `,
})
export class SoggettoPage extends Scheda implements OnInit {
  private readonly api = inject(SoggettiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  /** Parametro della rotta; assente per un nuovo soggetto. */
  readonly id = input<string>();
  readonly forme = FORME;
  readonly soggetto = signal<Soggetto | null>(null);
  readonly form = signal<SoggettoInput | null>(null);
  readonly simili = signal<SoggettoSimile[]>([]);
  readonly esistente = signal<number | null>(null);

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    if (!id) {
      // Il ruolo di partenza è quello della scheda dell'elenco da cui si arriva.
      const ruolo = this.route.snapshot.queryParamMap.get('ruolo');
      const stato = ruolo === 'fornitore' ? null : ruolo === 'cliente' ? 'Cliente' : 'Potenziale';
      this.form.set(soggettoVuoto(stato, ruolo === 'fornitore'));
      return;
    }
    await this.esegui(async () => this.mostra(await this.api.soggetto(id)));
  }

  /** @param comunque per un nuovo soggetto: salva anche se ne esistono di simili. */
  async salva(f: SoggettoInput, comunque: boolean): Promise<void> {
    const attuale = this.soggetto();
    this.esistente.set(null);
    await this.esegui(async () => {
      if (!attuale && !comunque) {
        const simili = await this.api.simili(f);
        this.simili.set(simili);
        if (simili.length) return;
      }
      try {
        const salvato = await this.api.salva(f, attuale?.id);
        this.simili.set([]);
        this.mostra(salvato);
        await this.avvisa('Soggetto salvato');
        if (!attuale) await this.router.navigate(['/gestione/soggetti', salvato.id], { replaceUrl: true });
      } catch (e) {
        this.esistente.set(soggettoEsistente(e));
        throw e;
      }
    });
  }

  async diventaCliente(): Promise<void> {
    await this.esegui(async () => {
      this.mostra(await this.api.diventaCliente(this.soggetto()!.id));
      await this.avvisa('Ora è un cliente');
    });
  }

  async elimina(): Promise<void> {
    const s = this.soggetto()!;
    if (!(await this.conferma(`Eliminare ${s.nomeCompleto}, con contatti e diario?`))) return;
    await this.esegui(async () => {
      const disattivato = await this.api.elimina(s.id);
      await this.avvisa(disattivato ? 'Soggetto in uso: è stato disattivato' : 'Soggetto eliminato');
      await this.router.navigateByUrl('/gestione/soggetti');
    });
  }

  /** La data cambiata dal diario, senza perdere le modifiche non salvate del modulo. */
  prossimoAggiornato(s: Soggetto): void {
    this.soggetto.set(s);
    const f = this.form();
    if (f) f.prossimoContatto = s.prossimoContatto;
  }

  mostra(s: Soggetto): void {
    this.soggetto.set(s);
    const { id: _id, nomeCompleto: _nome, ...campi } = s;
    this.form.set(campi);
  }
}

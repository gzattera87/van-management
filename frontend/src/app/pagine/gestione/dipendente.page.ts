import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AlertController,
  IonBackButton,
  IonBadge,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonSelect,
  IonSelectOption,
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import type { Costo, Dipendente, DipendenteInput, RapportoPersona, Ruolo } from '../../core/modelli';
import { SoggettiService, type Soggetto } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { CreazioneRapidaSoggettoComponent } from '../../shared/creazione-rapida-soggetto.component';
import { CostoEffettivoComponent } from './costo-effettivo.component';
import { InvitoDipendente } from './invito-dipendente';

const NUOVO: DipendenteInput = {
  nome: '',
  cognome: '',
  email: '',
  ruolo: 'Operatore',
  registraOre: true,
  oreGiornata: 8,
  rapporto: 'Dipendente',
  soggettoId: null,
};

/** Scheda di un dipendente o collaboratore: dati, invito e storico del costo orario (solo Amministratore). */
@Component({
  selector: 'app-dipendente',
  imports: [
    FormsModule,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonButton,
    IonText,
    IonBadge,
    InvitoDipendente,
    CostoEffettivoComponent,
    CampoRicercaComponent,
    CreazioneRapidaSoggettoComponent,
  ],
  styles: `
    .fornitore {
      padding: 8px 16px;
    }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/gestione/dipendenti" text="Dipendenti" /></ion-buttons>
        <ion-title>{{ titolo() }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (nuovoFornitore() !== null) {
        <app-creazione-rapida-soggetto
          [testo]="nuovoFornitore()!"
          (creato)="creato($event)"
          (annullato)="nuovoFornitore.set(null)"
        />
      } @else if (form(); as f) {
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              <ion-select
                label="Rapporto"
                name="rapporto"
                interface="popover"
                [ngModel]="f.rapporto"
                (ngModelChange)="cambiaRapporto($event)"
                data-testid="campo-rapporto"
              >
                <ion-select-option value="Dipendente">Dipendente</ion-select-option>
                <ion-select-option value="Collaboratore">Collaboratore (partita IVA)</ion-select-option>
              </ion-select>
            </ion-item>
            @if (f.rapporto === 'Collaboratore') {
              <div class="fornitore" data-testid="campo-fornitore">
                @if (fornitore(); as s) {
                  Fornitore che fattura: <strong>{{ s.etichetta }}</strong>
                  <ion-button fill="clear" size="small" (click)="scegliFornitore(null)" data-testid="cambia-fornitore"
                    >Cambia</ion-button
                  >
                } @else {
                  <app-campo-ricerca
                    etichetta="Fornitore che fattura"
                    nuovo="+ Nuovo fornitore"
                    [cerca]="cercaFornitore"
                    (scelta)="scegliFornitore($event)"
                    (nuovoRichiesto)="nuovoFornitore.set($event)"
                  />
                }
              </div>
            }
            <ion-item>
              <ion-input
                label="Nome"
                labelPlacement="floating"
                name="nome"
                [(ngModel)]="f.nome"
                required
                data-testid="campo-nome"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Cognome"
                labelPlacement="floating"
                name="cognome"
                [(ngModel)]="f.cognome"
                required
                data-testid="campo-cognome"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Email"
                labelPlacement="floating"
                name="email"
                type="email"
                [(ngModel)]="f.email"
                required
                data-testid="campo-email"
              />
            </ion-item>
            <ion-item>
              <ion-select
                label="Ruolo"
                name="ruolo"
                interface="popover"
                [(ngModel)]="f.ruolo"
                [disabled]="f.rapporto === 'Collaboratore'"
                data-testid="campo-ruolo"
              >
                @for (r of ruoli; track r) {
                  <ion-select-option [value]="r">{{ r }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-toggle name="registraOre" [(ngModel)]="f.registraOre" data-testid="campo-registra-ore"
                >Registra le ore</ion-toggle
              >
            </ion-item>
            <ion-item>
              <ion-input
                label="Ore di lavoro al giorno"
                labelPlacement="floating"
                name="oreGiornata"
                type="number"
                inputmode="decimal"
                min="0.5"
                max="24"
                step="0.5"
                [(ngModel)]="f.oreGiornata"
                data-testid="campo-ore-giornata"
              />
            </ion-item>
          </ion-list>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          @if (dipendente(); as d) {
            @if (d.attivo) {
              <ion-button
                fill="clear"
                color="danger"
                [disabled]="inCorso()"
                (click)="disattiva(d)"
                data-testid="disattiva"
              >
                Disattiva
              </ion-button>
            } @else {
              <ion-badge color="medium">Disattivato</ion-badge>
              <ion-button fill="outline" [disabled]="inCorso()" (click)="riattiva(d)" data-testid="riattiva"
                >Riattiva</ion-button
              >
            }
          }
        </form>
      }

      @if (dipendente(); as d) {
        @if (d.attivo && !d.collegato) {
          <app-invito-dipendente [dipendenteId]="d.id" />
        }

        <ion-list lines="full" class="ion-margin-top" data-testid="costi">
          <ion-list-header data-testid="titolo-costi">{{
            aTariffa() ? 'Tariffa oraria concordata (IVA esclusa)' : 'Costo orario aziendale'
          }}</ion-list-header>
          @for (c of costi(); track c.id) {
            <ion-item data-testid="costo">
              <ion-label>Dal {{ data(c.dal) }}: {{ importo(c.costoOrario) }}/h</ion-label>
              @if (c.id === inVigore()) {
                <ion-badge color="primary" slot="end">In vigore</ion-badge>
              }
              <ion-button
                slot="end"
                fill="clear"
                color="danger"
                (click)="eliminaCosto(c)"
                data-testid="elimina-costo"
                [attr.aria-label]="(aTariffa() ? 'Elimina la tariffa dal ' : 'Elimina il costo dal ') + data(c.dal)"
                >Elimina</ion-button
              >
            </ion-item>
          } @empty {
            <ion-item
              ><ion-label>{{
                aTariffa() ? 'Nessuna tariffa registrata' : 'Nessun costo registrato'
              }}</ion-label></ion-item
            >
          }
        </ion-list>
        <form (ngSubmit)="aggiungiCosto()">
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Valido dal"
                labelPlacement="stacked"
                name="dal"
                type="date"
                [(ngModel)]="dal"
                data-testid="costo-dal"
              />
            </ion-item>
            <ion-item>
              <ion-input
                [label]="aTariffa() ? 'Tariffa oraria concordata (€)' : 'Costo orario (€)'"
                labelPlacement="floating"
                name="costo"
                type="number"
                inputmode="decimal"
                min="0"
                step="0.01"
                [(ngModel)]="costo"
                data-testid="costo-importo"
              />
            </ion-item>
          </ion-list>
          @if (erroreCosto()) {
            <ion-text color="danger"
              ><p role="alert" data-testid="errore-costo">{{ erroreCosto() }}</p></ion-text
            >
          }
          <ion-button type="submit" fill="outline" [disabled]="inCorso()" data-testid="aggiungi-costo">{{
            aTariffa() ? 'Aggiungi tariffa' : 'Aggiungi costo'
          }}</ion-button>
        </form>

        @if (!aTariffa()) {
          <app-costo-effettivo [dipendenteId]="d.id" (usato)="ricaricaCosti(d.id)" />
        }
      }
    </ion-content>
  `,
})
export class DipendentePage implements OnInit {
  private readonly api = inject(AnagraficheService);
  private readonly soggetti = inject(SoggettiService);
  private readonly router = inject(Router);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  /** Parametro della rotta; assente per una persona nuova. */
  readonly id = input<string>();
  readonly ruoli: Ruolo[] = ['Amministratore', 'Ufficio', 'Operatore'];

  readonly dipendente = signal<Dipendente | null>(null);
  readonly form = signal<DipendenteInput | null>(null);
  readonly fornitore = signal<Voce | null>(null);
  /** Testo da cui creare un fornitore; null = non se ne sta creando uno. */
  readonly nuovoFornitore = signal<string | null>(null);
  /** Collaboratore già salvato: il costo orario è la tariffa concordata e non ci sono stipendi. */
  readonly aTariffa = computed(() => this.dipendente()?.rapporto === 'Collaboratore');
  readonly costi = signal<Costo[]>([]);
  readonly errore = signal('');
  readonly erroreCosto = signal('');
  readonly inCorso = signal(false);
  readonly titolo = computed(() => {
    const d = this.dipendente();
    return d ? `${d.nome} ${d.cognome}` : 'Nuova persona';
  });
  /** Il costo più recente non successivo a oggi. */
  readonly inVigore = computed(() => this.costi().find((c) => c.dal <= oggiIso())?.id ?? null);

  dal = oggiIso();
  costo: number | string | null = null;

  readonly data = dataIt;
  readonly importo = euro;

  readonly cercaFornitore = async (q: string): Promise<Voce[]> =>
    (await this.soggetti.cercaFornitori(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    if (!id) {
      this.form.set({ ...NUOVO });
      return;
    }
    try {
      const [d] = await Promise.all([this.api.dipendente(id), this.caricaCosti(id)]);
      this.mostra(d);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  /** Un collaboratore lavora solo in officina; un dipendente non ha un fornitore. */
  cambiaRapporto(rapporto: RapportoPersona): void {
    this.form.update((f) => f && { ...f, rapporto, ruolo: rapporto === 'Collaboratore' ? 'Operatore' : f.ruolo });
    if (rapporto === 'Dipendente') this.scegliFornitore(null);
  }

  scegliFornitore(v: Voce | null): void {
    this.fornitore.set(v);
    this.form.update((f) => f && { ...f, soggettoId: v?.id ?? null });
  }

  creato(s: Soggetto): void {
    this.nuovoFornitore.set(null);
    this.scegliFornitore({ id: s.id, etichetta: s.nomeCompleto });
  }

  async salva(f: DipendenteInput): Promise<void> {
    if (f.rapporto === 'Collaboratore' && !f.soggettoId) {
      this.errore.set('Scegli il fornitore che fattura il lavoro del collaboratore');
      return;
    }
    await this.esegui(this.errore, async () => {
      const esistente = this.dipendente()?.id;
      const d = await this.api.salvaDipendente({ ...f, oreGiornata: numero(f.oreGiornata) ?? 8 }, esistente);
      this.mostra(d);
      await this.avvisa(d.rapporto === 'Collaboratore' ? 'Collaboratore salvato' : 'Dipendente salvato');
      // La scheda appena creata mostra invito e costi.
      if (!esistente) await this.router.navigate(['/gestione/dipendenti', d.id], { replaceUrl: true });
    });
  }

  async disattiva(d: Dipendente): Promise<void> {
    const conferma = await this.conferma(
      `Disattivare ${d.nome} ${d.cognome}?`,
      'Non potrà più accedere ai dati dell’azienda; lo storico resta.',
      'Disattiva',
    );
    if (!conferma) return;
    await this.esegui(this.errore, async () => {
      await this.api.disattivaDipendente(d.id);
      this.mostra(await this.api.dipendente(d.id));
    });
  }

  async riattiva(d: Dipendente): Promise<void> {
    await this.esegui(this.errore, async () => {
      await this.api.riattivaDipendente(d.id);
      this.mostra(await this.api.dipendente(d.id));
    });
  }

  async aggiungiCosto(): Promise<void> {
    const id = this.dipendente()!.id;
    const costoOrario = numero(this.costo);
    if (!this.dal || costoOrario === null) {
      this.erroreCosto.set(`Indica la data e ${this.aTariffa() ? 'la tariffa oraria' : 'il costo orario'}`);
      return;
    }
    await this.esegui(this.erroreCosto, async () => {
      await this.api.aggiungiCosto(id, { dal: this.dal, costoOrario });
      this.costo = null;
      await this.caricaCosti(id);
    });
  }

  async eliminaCosto(c: Costo): Promise<void> {
    const id = this.dipendente()!.id;
    if (
      !(await this.conferma(
        `Eliminare ${this.aTariffa() ? 'la tariffa' : 'il costo'} dal ${dataIt(c.dal)}?`,
        '',
        'Elimina',
      ))
    )
      return;
    await this.esegui(this.erroreCosto, async () => {
      await this.api.eliminaCosto(id, c.id);
      await this.caricaCosti(id);
    });
  }

  async ricaricaCosti(id: number): Promise<void> {
    await this.esegui(this.erroreCosto, () => this.caricaCosti(id));
  }

  private async caricaCosti(id: number): Promise<void> {
    const costi = await this.api.costi(id);
    this.costi.set([...costi].sort((a, b) => b.dal.localeCompare(a.dal)));
  }

  private mostra(d: Dipendente): void {
    this.dipendente.set(d);
    const { nome, cognome, email, ruolo, registraOre, oreGiornata, rapporto, soggettoId } = d;
    this.form.set({ nome, cognome, email, ruolo, registraOre, oreGiornata, rapporto, soggettoId });
    this.fornitore.set(soggettoId ? { id: soggettoId, etichetta: d.soggetto ?? '' } : null);
  }

  private async esegui(errore: { set(v: string): void }, azione: () => Promise<void>): Promise<void> {
    errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string): Promise<void> {
    await (await this.toast.create({ message, duration: 2000, position: 'top' })).present();
  }

  private async conferma(header: string, message: string, testo: string): Promise<boolean> {
    const a = await this.alert.create({
      header,
      message,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: testo, role: 'destructive', htmlAttributes: { 'data-testid': 'conferma' } },
      ],
    });
    await a.present();
    return (await a.onDidDismiss()).role === 'destructive';
  }
}

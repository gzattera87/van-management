import { Component, computed, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { addIcons } from 'ionicons';
import { add, cloudUploadOutline } from 'ionicons/icons';
import {
  IonBadge, IonButton, IonButtons, IonContent, IonFab, IonFabButton, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonNote,
  IonReorder, IonReorderGroup, IonSearchbar, IonSegment, IonSegmentButton, IonToggle, IonToolbar,
  ModalController, ReorderEndCustomEvent, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Attrezzatura, Cliente, Dipendente, Mezzo, TipoAttivita, UnitaMisura } from '../../core/modelli';
import { SessioneService } from '../../core/sessione.service';
import { type EsitoModale, ModaleAttivita, ModaleAttrezzatura, ModaleDipendente, ModaleMezzo, ModaleUnitaMisura } from './modali';
import { ModaleCliente } from './modali-clienti';

type Segmento = 'clienti' | 'dipendenti' | 'attivita' | 'unita' | 'attrezzature' | 'mezzi';

const euro = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR', maximumFractionDigits: 3 });

/** Scheda "Anagrafiche" dell'Amministratore: dipendenti, attività, unità di misura, attrezzature e mezzi, con i prezzi. */
@Component({
  selector: 'app-anagrafiche',
  imports: [
    IonHeader, IonToolbar, IonSegment, IonSegmentButton, IonLabel, IonSearchbar, IonContent, IonList, IonItem,
    IonNote, IonBadge, IonToggle, IonReorderGroup, IonReorder, IonFab, IonFabButton, IonIcon, IonButtons, IonButton,
  ],
  styles: `.riga-disattiva { opacity: 0.55; }`,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-segment [value]="segmento()" (ionChange)="segmento.set($any($event.detail.value))" scrollable>
          <ion-segment-button value="clienti" data-testid="segmento-clienti"><ion-label>Clienti</ion-label></ion-segment-button>
          <ion-segment-button value="dipendenti" data-testid="segmento-dipendenti"><ion-label>Dipendenti</ion-label></ion-segment-button>
          <ion-segment-button value="attivita" data-testid="segmento-attivita"><ion-label>Attività</ion-label></ion-segment-button>
          <ion-segment-button value="unita" data-testid="segmento-unita"><ion-label>Unità</ion-label></ion-segment-button>
          <ion-segment-button value="attrezzature" data-testid="segmento-attrezzature"><ion-label>Attrezzature</ion-label></ion-segment-button>
          <ion-segment-button value="mezzi" data-testid="segmento-mezzi"><ion-label>Mezzi</ion-label></ion-segment-button>
        </ion-segment>
      </ion-toolbar>
      <ion-toolbar>
        <ion-searchbar placeholder="Cerca" [value]="cerca()" (ionInput)="cerca.set($event.detail.value ?? '')" data-testid="cerca" />
        <ion-buttons slot="end">
          <ion-button (click)="importaDaExcel()" title="Importa da Excel" aria-label="Importa da Excel" data-testid="importa-excel">
            <ion-icon slot="icon-only" name="cloud-upload-outline" />
          </ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      <ion-list>
        <ion-item lines="full">
          <ion-toggle [checked]="mostraDisattivati()" (ionChange)="mostraDisattivati.set($event.detail.checked)" data-testid="mostra-disattivati">
            Mostra disattivati
          </ion-toggle>
        </ion-item>
        @if (segmento() === 'clienti') {
          <ion-item lines="full">
            <ion-toggle [checked]="soloDaVerificare()" (ionChange)="soloDaVerificare.set($event.detail.checked)" data-testid="solo-da-verificare">
              Solo da verificare
            </ion-toggle>
          </ion-item>
        }

        @switch (segmento()) {
          @case ('clienti') {
            @for (c of clienti(); track c.id) {
              <ion-item button (click)="apriCliente(c)" [class.riga-disattiva]="!c.attivo" data-testid="riga">
                <ion-label>
                  <h3>{{ c.nome }}</h3>
                  <p>{{ c.tipo }}{{ luogo(c) }}{{ c.indirizzi.length > 1 ? ' · ' + c.indirizzi.length + ' indirizzi' : '' }}</p>
                </ion-label>
                @if (c.daVerificare) { <ion-badge slot="end" color="warning" data-testid="badge-da-verificare">Da verificare</ion-badge> }
                @if (!c.attivo) { <ion-badge slot="end" color="medium">disattivato</ion-badge> }
              </ion-item>
            } @empty { <ion-item lines="none"><ion-label color="medium">Nessun cliente</ion-label></ion-item> }
          }
          @case ('dipendenti') {
            @for (d of filtra(dipendenti(), nomeDipendente); track d.id) {
              <ion-item button (click)="apriDipendente(d)" [class.riga-disattiva]="!d.attivo" data-testid="riga">
                <ion-label>
                  <h3>{{ d.cognome }} {{ d.nome }}</h3>
                  <p>{{ d.email }} · {{ d.ruolo }}{{ d.registraOre ? '' : ' · non registra ore' }}{{ d.collegato ? '' : ' · mai entrato' }}</p>
                </ion-label>
                @if (!d.attivo) { <ion-badge slot="end" color="medium">disattivato</ion-badge> }
                @if (d.costoOrario !== null) { <ion-note slot="end">{{ prezzo(d.costoOrario) }}/h</ion-note> }
              </ion-item>
            } @empty { <ion-item lines="none"><ion-label color="medium">Nessun dipendente</ion-label></ion-item> }
          }
          @case ('attivita') {
            <ion-reorder-group [disabled]="!riordinabile()" (ionReorderEnd)="riordina('tipi-attivita', $event)">
              @for (a of filtra(attivita(), nome); track a.id) {
                <ion-item button (click)="apri(modaleAttivita, a)" [class.riga-disattiva]="!a.attivo" data-testid="riga">
                  <ion-label>{{ a.nome }}</ion-label>
                  @if (!a.attivo) { <ion-badge slot="end" color="medium">disattivata</ion-badge> }
                  <ion-note slot="end">{{ a.tariffaOraria === null ? 'tariffa del dipendente' : prezzo(a.tariffaOraria) + '/h' }}</ion-note>
                  <ion-reorder slot="end" />
                </ion-item>
              } @empty { <ion-item lines="none"><ion-label color="medium">Nessuna attività</ion-label></ion-item> }
            </ion-reorder-group>
          }
          @case ('unita') {
            <ion-reorder-group [disabled]="!riordinabile()" (ionReorderEnd)="riordina('unita-misura', $event)">
              @for (u of filtra(unita(), nomeUnita); track u.id) {
                <ion-item [button]="!u.sistema" (click)="apriUnita(u)" [class.riga-disattiva]="!u.attivo" data-testid="riga">
                  <ion-label>
                    <h3>{{ u.sigla }}</h3>
                    @if (u.descrizione) { <p>{{ u.descrizione }}</p> }
                  </ion-label>
                  @if (u.sistema) { <ion-badge slot="end" color="medium" data-testid="badge-sistema">sistema</ion-badge> }
                  @if (!u.attivo) { <ion-badge slot="end" color="medium">disattivata</ion-badge> }
                  <ion-reorder slot="end" />
                </ion-item>
              } @empty { <ion-item lines="none"><ion-label color="medium">Nessuna unità di misura</ion-label></ion-item> }
            </ion-reorder-group>
          }
          @case ('attrezzature') {
            <ion-reorder-group [disabled]="!riordinabile()" (ionReorderEnd)="riordina('attrezzature', $event)">
              @for (a of filtra(attrezzature(), nome); track a.id) {
                <ion-item button (click)="apri(modaleAttrezzatura, a)" [class.riga-disattiva]="!a.attivo" data-testid="riga">
                  <ion-label>
                    <h3>{{ a.nome }}</h3>
                    <p>{{ a.tipoCosto === 'Orario' ? 'A ore' : 'A unità' }}</p>
                  </ion-label>
                  @if (!a.attivo) { <ion-badge slot="end" color="medium">disattivata</ion-badge> }
                  <ion-note slot="end">{{ prezzo(a.costo) }}/{{ a.unitaMisura }}</ion-note>
                  <ion-reorder slot="end" />
                </ion-item>
              } @empty { <ion-item lines="none"><ion-label color="medium">Nessuna attrezzatura</ion-label></ion-item> }
            </ion-reorder-group>
          }
          @case ('mezzi') {
            @for (m of filtra(mezzi(), nomeMezzo); track m.id) {
              <ion-item button (click)="apri(modaleMezzo, m)" [class.riga-disattiva]="!m.attivo" data-testid="riga">
                <ion-label>
                  <h3>{{ m.nome }}</h3>
                  @if (m.targa) { <p>{{ m.targa }}</p> }
                </ion-label>
                @if (!m.attivo) { <ion-badge slot="end" color="medium">disattivato</ion-badge> }
                <ion-note slot="end">{{ m.costoKm === null ? 'costo km predefinito' : prezzo(m.costoKm) + '/km' }}</ion-note>
              </ion-item>
            } @empty { <ion-item lines="none"><ion-label color="medium">Nessun mezzo</ion-label></ion-item> }
          }
        }
      </ion-list>

      <ion-fab slot="fixed" vertical="bottom" horizontal="end">
        <ion-fab-button (click)="nuovo()" aria-label="Aggiungi" data-testid="nuovo"><ion-icon name="add" /></ion-fab-button>
      </ion-fab>
    </ion-content>`,
})
export class AnagrafichePage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly modal = inject(ModalController);
  private readonly toast = inject(ToastController);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly sessione = inject(SessioneService);
  private readonly router = inject(Router);

  readonly modaleAttivita = ModaleAttivita;
  readonly modaleAttrezzatura = ModaleAttrezzatura;
  readonly modaleMezzo = ModaleMezzo;

  readonly segmento = signal<Segmento>('clienti');
  readonly cerca = signal('');
  readonly mostraDisattivati = signal(false);
  readonly soloDaVerificare = signal(false);
  /** Filtrati dal server: la ricerca ignora maiuscole e accenti e guarda anche comuni ed etichette degli indirizzi. */
  readonly clienti = signal<Cliente[]>([]);
  private attesaRicerca?: ReturnType<typeof setTimeout>;
  readonly dipendenti = signal<Dipendente[]>([]);
  readonly attivita = signal<TipoAttivita[]>([]);
  readonly unita = signal<UnitaMisura[]>([]);
  readonly attrezzature = signal<Attrezzatura[]>([]);
  readonly mezzi = signal<Mezzo[]>([]);
  /** Il riordino ha senso solo sull'elenco completo: niente ricerca e disattivati inclusi o esclusi in blocco. */
  readonly riordinabile = computed(() => !this.cerca().trim());

  readonly nome = (x: { nome: string }) => x.nome;
  readonly nomeDipendente = (d: Dipendente) => `${d.nome} ${d.cognome} ${d.email}`;
  readonly nomeUnita = (u: UnitaMisura): string => `${u.sigla} ${u.descrizione ?? ''}`;
  readonly nomeMezzo = (m: Mezzo) => `${m.nome} ${m.targa ?? ''}`;

  constructor() {
    addIcons({ add, cloudUploadOutline });
    // Ricerca e filtri dei clienti: si rilegge dal server, con una breve attesa mentre si scrive.
    let primo = true;
    effect(() => {
      this.cerca(); this.mostraDisattivati(); this.soloDaVerificare();
      if (primo) { primo = false; return; } // il primo caricamento lo fa ionViewWillEnter
      clearTimeout(this.attesaRicerca);
      this.attesaRicerca = setTimeout(() => void this.caricaClienti(), 250);
    });
  }

  /** Si ricarica a ogni ingresso: la scheda resta in cache tra un cambio di azienda e l'altro. */
  ionViewWillEnter() { void this.carica(); }

  async carica() {
    try {
      const [d, a, u, t, m] = await Promise.all([
        this.api.dipendenti(), this.api.tipiAttivita(), this.api.unitaMisura(), this.api.attrezzature(), this.api.mezzi(),
        this.caricaClienti(),
      ]);
      this.dipendenti.set(d); this.attivita.set(a); this.unita.set(u); this.attrezzature.set(t); this.mezzi.set(m);
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e));
    }
  }

  async caricaClienti() {
    const filtro = {
      q: this.cerca(),
      attivi: this.mostraDisattivati() ? undefined : true,
      daVerificare: this.soloDaVerificare() ? true : undefined,
    };
    try {
      this.clienti.set(await this.api.clienti(filtro));
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e));
    }
  }

  /** " · Monza" (comune dell'indirizzo predefinito). */
  luogo(c: Cliente) {
    const i = c.indirizzi.find((x) => x.predefinito && x.attivo) ?? c.indirizzi[0];
    return i ? ` · ${i.comune}` : '';
  }

  async apriCliente(c?: Cliente) {
    const m = await this.modal.create({ component: ModaleCliente, componentProps: { dato: c } });
    await m.present();
    const { data, role } = await m.onWillDismiss();
    if (role !== 'salvato' && role !== 'eliminato') return;
    if (role === 'eliminato' && data === true) await this.avvisa('Cliente con interventi: è stato disattivato invece che eliminato');
    await this.caricaClienti();
  }

  filtra<T extends { attivo: boolean }>(elenco: T[], testo: (x: T) => string): T[] {
    const q = this.cerca().trim().toLowerCase();
    return elenco.filter((x) => (this.mostraDisattivati() || x.attivo) && (!q || testo(x).toLowerCase().includes(q)));
  }

  prezzo(v: number) { return euro.format(v); }

  nuovo() {
    switch (this.segmento()) {
      case 'clienti': return this.apriCliente();
      case 'dipendenti': return this.apriDipendente();
      case 'attivita': return this.apri(ModaleAttivita);
      case 'unita': return this.apri(ModaleUnitaMisura);
      case 'attrezzature': return this.apri(ModaleAttrezzatura);
      case 'mezzi': return this.apri(ModaleMezzo);
    }
  }

  /** Importazione da Excel dell'anagrafica del segmento corrente; al ritorno ionViewWillEnter ricarica gli elenchi. */
  importaDaExcel(): Promise<boolean> {
    const s = this.segmento();
    const anagrafica = s === 'attivita' ? 'tipi-attivita' : s === 'unita' ? 'unita-misura' : s;
    return this.router.navigate(['/anagrafiche/importa', anagrafica]);
  }

  /** L'unità delle ore è di sola lettura. */
  apriUnita(u: UnitaMisura): Promise<EsitoModale | undefined> | undefined {
    return u.sistema ? undefined : this.apri(ModaleUnitaMisura, u);
  }

  async apri(
    component: typeof ModaleAttivita | typeof ModaleUnitaMisura | typeof ModaleAttrezzatura | typeof ModaleMezzo,
    dato?: object,
  ): Promise<EsitoModale | undefined> {
    const componentProps = component === ModaleAttrezzatura ? { dato, elencoUnita: this.unita() } : { dato };
    const m = await this.modal.create({ component, componentProps });
    await m.present();
    const { data, role } = await m.onWillDismiss();
    if (role !== 'salvato' && role !== 'eliminato') {
      // Dall'attrezzatura si possono creare unità di misura, che restano anche se poi la si annulla.
      if (component === ModaleAttrezzatura) await this.carica();
      return undefined;
    }
    if (role === 'eliminato' && data === true) await this.avvisa('Elemento in uso: è stato disattivato invece che eliminato');
    await this.carica();
    return role;
  }

  async apriDipendente(d?: Dipendente) {
    const m = await this.modal.create({ component: ModaleDipendente, componentProps: { dato: d } });
    await m.present();
    const { role } = await m.onWillDismiss();
    if (role !== 'salvato') return;
    await this.carica();
    // Modifica di sé stessi: ruolo o RegistraOre possono essere cambiati, si rileggono i permessi.
    if (d && d.id === this.azienda.corrente()?.dipendenteId) {
      await this.sessione.carica();
      if (!this.azienda.amministratore()) await this.router.navigateByUrl('/' + this.azienda.tabIniziale(), { replaceUrl: true });
    }
  }

  async riordina(elenco: 'tipi-attivita' | 'unita-misura' | 'attrezzature', ev: ReorderEndCustomEvent): Promise<void> {
    const visibili: { id: number }[] =
      elenco === 'tipi-attivita' ? this.filtra(this.attivita(), this.nome)
      : elenco === 'unita-misura' ? this.filtra(this.unita(), this.nomeUnita)
      : this.filtra(this.attrezzature(), this.nome);
    const nuovi = ev.detail.complete(visibili) as { id: number }[];
    try {
      await this.api.riordina(elenco, nuovi.map((x) => x.id));
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e));
    }
    await this.carica();
  }

  private async avvisa(message: string) {
    const t = await this.toast.create({ message, duration: 3000, position: 'top' });
    await t.present();
  }
}

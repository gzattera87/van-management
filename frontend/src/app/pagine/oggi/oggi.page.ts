import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { addIcons } from 'ionicons';
import {
  add, alertCircleOutline, airplaneOutline, calendarOutline, chevronBack, chevronForward, cloudUploadOutline, constructOutline,
  ellipsisVertical, lockClosedOutline, peopleOutline,
} from 'ionicons/icons';
import {
  ActionSheetController, AlertController, IonBadge, IonButton, IonButtons, IonCard, IonCardContent, IonCardHeader, IonCardSubtitle,
  IonCardTitle, IonContent, IonFab, IonFabButton, IonFabList, IonHeader, IonIcon, IonLabel, IonNote, IonText, IonTitle,
  IonToolbar, ModalController, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AgendaService, GIORNI_AGENDA } from '../../core/agenda.service';
import { AssenzeService, COLORI_ASSENZA, descriviAssenza } from '../../core/assenze.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { CodaService, ElementoCodaAzienda, vistaElemento } from '../../core/coda.service';
import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { durata, etichettaGiorno, giornoEOra, numeroIt, oggiIso, oraBreve, spostaGiorni } from '../../core/formati';
import { InterventiService, ProposteService } from '../../core/interventi.service';
import { AgendaVoce, Assenza, AVVISO_OLTRE_10_ORE, Intervento, Proposta } from '../../core/modelli';
import { StatoMeseService } from '../../core/periodi.service';
import { ModaleAssenza } from './modale-assenza';

/**
 * Scheda "Oggi": assenze e proposte dei colleghi in testa, interventi della giornata scelta con il totale ore, il menu
 * "+" per aggiungere un intervento o un'assenza e il menu per copiare un'altra giornata. I lavori pianificati della
 * giornata si registrano con "Registra"; oggi si vedono anche quelli dei prossimi giorni. Un giorno futuro (dal link di
 * una notifica) mostra solo i lavori pianificati.
 */
@Component({
  selector: 'app-oggi',
  imports: [
    IonHeader, IonToolbar, IonButtons, IonButton, IonIcon, IonTitle, IonContent, IonCard, IonCardHeader, IonCardTitle,
    IonCardSubtitle, IonCardContent, IonNote, IonText, IonFab, IonFabButton, IonFabList, IonLabel, IonBadge,
  ],
  styles: `
    .totale { text-align: center; padding: 8px 16px 0; }
    .totale strong { font-size: 1.6rem; }
    ion-card { margin-bottom: 8px; }
    ul { margin: 4px 0 0; padding-left: 18px; }
    .proposta { border-left: 4px solid var(--ion-color-tertiary); }
    .lavoro { border-left: 4px solid var(--ion-color-primary); }
    .lavoro ion-card-title { font-size: 1.1rem; }
    .lavoro ion-badge { float: right; }
    h2.sezione { font-size: 1rem; margin: 12px 16px 0; }
    .azioni { display: flex; gap: 4px; margin-top: 8px; }
    .assenza { border-left: 6px solid; }
    .assenza ion-card-title { font-size: 1.1rem; }
    .in-coda { border-left: 4px solid var(--ion-color-warning); }
    .in-coda.da-correggere { border-left-color: var(--ion-color-danger); }
    .in-coda ion-badge { float: right; }
    ion-fab-list ion-fab-button { --background: var(--ion-color-light); }
    ion-fab-list ion-label {
      position: absolute; right: 56px; white-space: nowrap; background: var(--ion-color-light); padding: 4px 8px;
      border-radius: 6px; font-size: 0.85rem; box-shadow: 0 1px 3px rgba(0, 0, 0, 0.2);
    }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="sposta(-1)" aria-label="Giorno precedente" data-testid="giorno-precedente"><ion-icon slot="icon-only" name="chevron-back" /></ion-button>
        </ion-buttons>
        <ion-title class="ion-text-center" data-testid="giorno">{{ etichetta() }}</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="sposta(1)" [disabled]="eOggi() || futuro()" aria-label="Giorno successivo" data-testid="giorno-successivo"><ion-icon slot="icon-only" name="chevron-forward" /></ion-button>
          <ion-button (click)="menu()" aria-label="Altre azioni" data-testid="menu-giornata"><ion-icon slot="icon-only" name="ellipsis-vertical" /></ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content>
      @if (lavori().length) {
        <h2 class="sezione">Lavori pianificati</h2>
        @for (v of lavori(); track v.lavoroId) {
          <ion-card class="lavoro" data-testid="card-lavoro">
            <ion-card-header>
              @if (v.stato === 'Svolto') {
                <ion-badge color="success" data-testid="lavoro-svolto">Svolto</ion-badge>
              } @else if (lavoriInCoda().has(v.lavoroId)) {
                <ion-badge color="warning">Da inviare</ion-badge>
              }
              <ion-card-title>{{ intestazione(v) }}</ion-card-title>
              <ion-card-subtitle>{{ v.indirizzoCompleto }}</ion-card-subtitle>
            </ion-card-header>
            <ion-card-content>
              <p>{{ riassunto(v) }}</p>
              @if (v.note) { <p>{{ v.note }}</p> }
              <div class="azioni">
                @if (registrabile(v)) {
                  <ion-button size="small" (click)="registra(v)" data-testid="registra-lavoro">Registra</ion-button>
                }
                <ion-button size="small" fill="outline" (click)="aggiungiAlCalendario(v)" data-testid="aggiungi-calendario">
                  <ion-icon slot="start" name="calendar-outline" />Aggiungi al calendario
                </ion-button>
              </div>
            </ion-card-content>
          </ion-card>
        }
      } @else if (futuro() && caricato()) {
        <p class="ion-padding ion-text-center"><ion-note>Nessun lavoro pianificato in questa giornata</ion-note></p>
      }
      @if (agendaDel(); as d) {
        <p class="ion-text-center" data-testid="agenda-offline"><ion-note>Lavori pianificati: dati del {{ giornoEOra(d) }}</ion-note></p>
      }
      @if (futuro()) {
        <div class="ion-text-center">
          <ion-button fill="clear" (click)="tornaAOggi()" data-testid="torna-a-oggi">Torna a oggi</ion-button>
        </div>
      }

      @for (a of assenze(); track a.id) {
        <ion-card class="assenza" [style.border-left-color]="colori[a.tipo]" [button]="modificabile()" (click)="apriAssenza(a)" data-testid="card-assenza">
          <ion-card-header>
            <ion-card-title [style.color]="colori[a.tipo]">{{ a.tipo }}</ion-card-title>
            <ion-card-subtitle>{{ a.giornataIntera ? 'Giornata intera' : durata(a.minuti ?? 0) }}{{ a.note ? ' · ' + a.note : '' }}</ion-card-subtitle>
          </ion-card-header>
        </ion-card>
      }

      @for (p of proposte(); track p.id) {
        <ion-card class="proposta" data-testid="card-proposta">
          <ion-card-header>
            <ion-card-subtitle><ion-icon name="people-outline" /> {{ p.mittente }} ti ha indicato tra i presenti</ion-card-subtitle>
            <ion-card-title>{{ p.clienteNome }}</ion-card-title>
            <ion-card-subtitle>{{ p.indirizzoEtichetta ? p.indirizzoEtichetta + ' · ' : '' }}{{ p.indirizzo }}</ion-card-subtitle>
          </ion-card-header>
          <ion-card-content>
            <ul>
              @for (r of p.attivita; track $index) { <li>{{ r.nome }} {{ durata(r.minuti) }}</li> }
            </ul>
            @if (p.confermabile) {
              <div class="azioni">
                <ion-button size="small" (click)="conferma(p)" [disabled]="inCorso()" data-testid="conferma-proposta">Conferma</ion-button>
                <ion-button size="small" fill="outline" (click)="modifica(p)" data-testid="modifica-proposta">Modifica</ion-button>
                <ion-button size="small" fill="clear" color="medium" (click)="ignora(p)" [disabled]="inCorso()" data-testid="ignora-proposta">Ignora</ion-button>
              </div>
            } @else {
              <p><ion-note><ion-icon name="lock-closed-outline" /> Mese non più modificabile: non si può confermare</ion-note></p>
            }
          </ion-card-content>
        </ion-card>
      }

      @if (!futuro()) {
        <div class="totale">
          <strong data-testid="totale-ore">{{ totale() }}</strong>
          <ion-note> · {{ numero() }} {{ numero() === 1 ? 'intervento' : 'interventi' }}</ion-note>
        </div>
      }
      @if (oltre10()) {
        <ion-text color="warning"><p class="ion-text-center" data-testid="avviso-10-ore"><ion-icon name="alert-circle-outline" /> Più di 10 ore oggi: controlla</p></ion-text>
      }

      @for (c of inCoda(); track c.elemento.chiave) {
        <ion-card class="in-coda" [class.da-correggere]="c.elemento.stato === 'DaCorreggere'" button (click)="apriCoda(c.elemento)" data-testid="card-coda">
          <ion-card-header>
            @if (c.elemento.stato === 'DaCorreggere') {
              <ion-badge color="danger" data-testid="etichetta-coda">Da correggere</ion-badge>
            } @else {
              <ion-badge color="warning" data-testid="etichetta-coda"><ion-icon name="cloud-upload-outline" /> Da inviare</ion-badge>
            }
            <ion-card-title>{{ c.vista.clienteNome }}</ion-card-title>
            <ion-card-subtitle>{{ c.vista.indirizzoEtichetta ? c.vista.indirizzoEtichetta + ' · ' : '' }}{{ c.vista.indirizzo }}</ion-card-subtitle>
          </ion-card-header>
          <ion-card-content>
            <ul>
              @for (r of c.vista.attivita; track $index) { <li>{{ r.nome }} {{ durata(r.minuti) }}{{ r.descrizione ? ' (' + r.descrizione + ')' : '' }}</li> }
            </ul>
            @if (c.vista.attrezzature.length) {
              <p>{{ attrezzature(c.vista) }}</p>
            }
            <p>{{ c.vista.mezzoNome ?? 'Senza mezzo (con un collega)' }}</p>
            @if (c.elemento.stato === 'DaCorreggere') {
              <ion-text color="danger"><p data-testid="errore-coda">{{ c.elemento.errore }}</p></ion-text>
              <div class="azioni">
                <ion-button size="small" (click)="$event.stopPropagation(); apriCoda(c.elemento)" data-testid="modifica-coda">Modifica</ion-button>
                <ion-button size="small" fill="outline" (click)="$event.stopPropagation(); rinvia(c.elemento)" [disabled]="inCorso()" data-testid="rinvia-coda">Invia di nuovo</ion-button>
                <ion-button size="small" fill="clear" color="medium" (click)="$event.stopPropagation(); scarta(c.elemento)" data-testid="scarta-coda">Scarta</ion-button>
              </div>
            }
          </ion-card-content>
        </ion-card>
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
        @if (caricato() && !futuro() && !assenteTuttoIlGiorno() && !inCoda().length) {
          <p class="ion-padding ion-text-center" data-testid="giornata-vuota"><ion-note>Nessun intervento in questa giornata</ion-note></p>
        }
      }

      @if (prossimi().length) {
        <h2 class="sezione">Prossimi lavori</h2>
        @for (v of prossimi(); track v.lavoroId) {
          <ion-card class="lavoro" data-testid="card-prossimo">
            <ion-card-header>
              <ion-card-subtitle>{{ etichettaGiorno(v.data) }}</ion-card-subtitle>
              <ion-card-title>{{ intestazione(v) }}</ion-card-title>
              <ion-card-subtitle>{{ v.indirizzoCompleto }}</ion-card-subtitle>
            </ion-card-header>
            <ion-card-content>
              <p>{{ riassunto(v) }}</p>
              @if (v.note) { <p>{{ v.note }}</p> }
              <div class="azioni">
                <ion-button size="small" fill="outline" (click)="aggiungiAlCalendario(v)" data-testid="aggiungi-calendario">
                  <ion-icon slot="start" name="calendar-outline" />Aggiungi al calendario
                </ion-button>
              </div>
            </ion-card-content>
          </ion-card>
        }
      }

      @if (futuro()) {
        <!-- niente da registrare in un giorno futuro -->
      } @else if (!modificabile()) {
        <p class="ion-text-center" data-testid="mese-chiuso"><ion-note><ion-icon name="lock-closed-outline" /> Mese chiuso alle modifiche</ion-note></p>
      } @else {
        <ion-fab slot="fixed" vertical="bottom" horizontal="end">
          <ion-fab-button aria-label="Aggiungi" data-testid="nuovo"><ion-icon name="add" /></ion-fab-button>
          <ion-fab-list side="top">
            <ion-fab-button (click)="nuovaAssenza()" aria-label="Nuova assenza" data-testid="nuova-assenza">
              <ion-icon name="airplane-outline" /><ion-label>Assenza</ion-label>
            </ion-fab-button>
            <ion-fab-button (click)="nuovo()" aria-label="Nuovo intervento" data-testid="nuovo-intervento">
              <ion-icon name="construct-outline" /><ion-label>Intervento</ion-label>
            </ion-fab-button>
          </ion-fab-list>
        </ion-fab>
      }
    </ion-content>`,
})
export class OggiPage implements ViewWillEnter {
  private readonly api = inject(InterventiService);
  private readonly proposteApi = inject(ProposteService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastController);
  private readonly alert = inject(AlertController);
  private readonly actionSheet = inject(ActionSheetController);
  private readonly statoMese = inject(StatoMeseService);
  private readonly assenzeApi = inject(AssenzeService);
  private readonly cataloghi = inject(CataloghiService);
  private readonly modal = inject(ModalController);
  private readonly clienti = inject(ClientiService);
  private readonly coda = inject(CodaService);
  private readonly agenda = inject(AgendaService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly colori = COLORI_ASSENZA;
  readonly data = signal(oggiIso());
  readonly interventi = signal<Intervento[]>([]);
  /** Assenze della giornata (ferie, permessi, maltempo…). */
  readonly assenze = signal<Assenza[]>([]);
  readonly assenteTuttoIlGiorno = computed(() => this.assenze().some((a) => a.giornataIntera));
  /** Proposte dei colleghi in attesa per la giornata. */
  readonly proposte = signal<Proposta[]>([]);
  /** Propri lavori pianificati della giornata mostrata e, solo oggi, dei giorni successivi. */
  readonly lavori = signal<AgendaVoce[]>([]);
  readonly prossimi = signal<AgendaVoce[]>([]);
  /** Ora della copia locale dell'agenda, quando manca la rete. */
  readonly agendaDel = signal<Date | null>(null);
  /** Lavori con un intervento ancora in coda: non si registrano di nuovo. */
  readonly lavoriInCoda = computed(() => new Set(this.coda.elementi().map((e) => e.payload.lavoroPianificatoId)));
  readonly giornoEOra = giornoEOra;
  readonly etichettaGiorno = etichettaGiorno;
  readonly caricato = signal(false);
  readonly inCorso = signal(false);
  /** Il mese della giornata accetta nuovi interventi e modifiche (per il ruolo corrente). */
  readonly modificabile = signal(true);
  readonly etichetta = computed(() => etichettaGiorno(this.data()));
  readonly eOggi = computed(() => this.data() === oggiIso());
  readonly futuro = computed(() => this.data() > oggiIso());
  /** Interventi della giornata ancora sul dispositivo (coda dell'azienda corrente), con i nomi dalle copie locali. */
  readonly inCoda = computed(() => this.coda.elementi()
    .filter((e) => e.payload.data === this.data())
    .map((elemento) => ({ elemento, vista: vistaElemento(elemento, this.cataloghi.cataloghi(), this.clienti.clienti()) })));
  /** Il totale conta anche gli interventi non ancora inviati. */
  readonly minuti = computed(() => this.interventi().reduce((s, i) => s + i.minutiTotali, 0)
    + this.inCoda().reduce((s, c) => s + c.vista.minutiTotali, 0));
  readonly numero = computed(() => this.interventi().length + this.inCoda().length);
  readonly totale = computed(() => (this.minuti() ? durata(this.minuti()) : '0 h'));
  readonly oltre10 = computed(() => this.interventi().some((i) => i.avvisi.includes(AVVISO_OLTRE_10_ORE)));
  readonly durata = durata;

  constructor() {
    addIcons({
      add, chevronBack, chevronForward, alertCircleOutline, lockClosedOutline, ellipsisVertical, peopleOutline, airplaneOutline,
      constructOutline, cloudUploadOutline, calendarOutline,
    });
    // Interventi della coda accettati dal server: si rilegge la giornata (ora sono interventi del server).
    let primo = true;
    effect(() => {
      this.coda.inviati();
      if (primo) { primo = false; return; }
      untracked(() => void this.carica());
    });
  }

  /** `?data=` arriva dallo Storico, dal modulo dopo il salvataggio o da una notifica (anche per un giorno futuro). */
  ionViewWillEnter() {
    const d = this.route.snapshot.queryParamMap.get('data');
    if (d && /^\d{4}-\d{2}-\d{2}$/.test(d)) this.data.set(d);
    void this.carica();
  }

  /** Da un giorno futuro "precedente" riporta a oggi. */
  async sposta(giorni: number) {
    await this.vaiA(this.futuro() ? oggiIso() : spostaGiorni(this.data(), giorni));
  }

  tornaAOggi() { return this.vaiA(oggiIso()); }

  private async vaiA(data: string) {
    this.data.set(data);
    await this.router.navigate([], { queryParams: { data }, replaceUrl: true });
    await this.carica();
  }

  async carica() {
    const data = this.data();
    void this.caricaProposte(data);
    void this.caricaAssenze(data);
    void this.caricaAgenda(data);
    // Nomi per le card della coda: senza rete arrivano dalle copie locali.
    if (!this.cataloghi.cataloghi()) void this.cataloghi.carica().catch(() => undefined);
    if (!this.clienti.clienti()) void this.clienti.carica().catch(() => undefined);
    try {
      void this.verificaMese(data);
      const elenco = await this.api.elenco(data);
      if (data === this.data()) this.interventi.set(elenco);
    } catch (e) {
      this.interventi.set([]);
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.caricato.set(true);
    }
  }

  /** Le proposte non devono impedire di vedere la giornata: in caso di errore non si mostrano. */
  private async caricaProposte(data: string) {
    try {
      const elenco = await this.proposteApi.elenco(data);
      if (data === this.data()) this.proposte.set(elenco);
    } catch {
      if (data === this.data()) this.proposte.set([]);
    }
  }

  /** Come le proposte: un errore non impedisce di vedere gli interventi. */
  private async caricaAssenze(data: string) {
    try {
      const elenco = await this.assenzeApi.elenco(data);
      if (data === this.data()) this.assenze.set(elenco);
    } catch {
      if (data === this.data()) this.assenze.set([]);
    }
  }

  /** Come le proposte: un errore non impedisce di vedere gli interventi. */
  private async caricaAgenda(data: string) {
    const oggi = oggiIso();
    let voci: AgendaVoce[] = [];
    let datiDel: Date | null = null;
    if (this.azienda.registraOre()) {
      try {
        ({ voci, datiDel } = await this.agenda.elenco(data, data === oggi ? spostaGiorni(oggi, GIORNI_AGENDA) : data));
      } catch { /* senza agenda */ }
    }
    if (data !== this.data()) return;
    this.lavori.set(voci.filter((v) => v.data === data));
    this.prossimi.set(data === oggi ? voci.filter((v) => v.data > oggi) : []);
    this.agendaDel.set(datiDel);
  }

  // --- Lavori pianificati ---

  /** "8:00 · Giulia Verdi · Villa". */
  intestazione(v: AgendaVoce) {
    return [v.oraInizio ? oraBreve(v.oraInizio) : null, v.clienteNome, v.indirizzoEtichetta].filter(Boolean).join(' · ');
  }

  /** "Potatura siepi 3 h · con Marco". */
  riassunto(v: AgendaVoce) {
    const attivita = v.attivita.map((a) => (a.minuti ? `${a.nome} ${durata(a.minuti)}` : a.nome)).join(', ');
    return [attivita, v.colleghi.length ? `con ${v.colleghi.join(', ')}` : ''].filter(Boolean).join(' · ');
  }

  registrabile(v: AgendaVoce) {
    return !this.futuro() && this.modificabile() && v.stato !== 'Svolto' && !this.lavoriInCoda().has(v.lavoroId);
  }

  registra(v: AgendaVoce) {
    return this.router.navigate(['/oggi', 'nuovo'], { queryParams: { lavoro: v.lavoroId, data: v.data } });
  }

  async aggiungiAlCalendario(v: AgendaVoce) {
    try {
      scaricaFile(await this.agenda.ics(v.lavoroId));
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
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
  apriCoda(e: ElementoCodaAzienda) { return this.router.navigate(['/oggi', 'nuovo'], { queryParams: { coda: e.chiave } }); }

  // --- Coda del dispositivo ---

  /** Rinvia un intervento "Da correggere" così com'è (es. dopo la riapertura del mese). */
  async rinvia(e: ElementoCodaAzienda) {
    this.inCorso.set(true);
    try {
      await this.coda.rinvia(e.chiave);
    } catch (err) {
      await this.avvisa(err instanceof Error ? err.message : messaggioErroreApi(err), 'danger');
    } finally {
      this.inCorso.set(false);
    }
  }

  async scarta(e: ElementoCodaAzienda) {
    const a = await this.alert.create({
      header: 'Scartare l\'intervento non inviato?',
      message: e.errore ?? undefined,
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Scarta', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-scarta' } }],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    try {
      await this.coda.scarta(e.chiave);
      await this.avvisa('Intervento scartato', 'medium');
    } catch (err) {
      await this.avvisa(err instanceof Error ? err.message : messaggioErroreApi(err), 'danger');
    }
  }
  apri(i: Intervento) { return this.router.navigate(['/oggi', i.id]); }

  // --- Assenze ---

  nuovaAssenza() { return this.moduloAssenza(); }

  apriAssenza(a: Assenza) { return this.modificabile() ? this.moduloAssenza(a) : undefined; }

  private async moduloAssenza(dato?: Assenza) {
    let passo = 15;
    try { passo = (await this.cataloghi.carica()).passoMinuti; } catch { /* passo predefinito: decide il server */ }
    const m = await this.modal.create({ component: ModaleAssenza, componentProps: { data: this.data(), dato, passo } });
    await m.present();
    const { data, role } = await m.onWillDismiss<Assenza[] | Assenza | undefined>();
    if (role === 'salvato') {
      const salvate = Array.isArray(data) ? data : data ? [data] : [];
      const testo = salvate.length > 1 ? `${salvate.length} giorni di ${salvate[0].tipo.toLowerCase()} registrati`
        : salvate.length ? `${descriviAssenza(salvate[0])} registrata` : 'Assenza registrata';
      await this.avvisa(testo, 'success');
    } else if (role === 'eliminato') {
      await this.avvisa('Assenza eliminata', 'medium');
    }
    if (role === 'salvato' || role === 'eliminato') await this.carica();
  }

  // --- Proposte dei colleghi ---

  async conferma(p: Proposta) {
    await this.esegui(async () => {
      await this.proposteApi.conferma(p.id);
      await this.avvisa('Intervento registrato', 'success');
    });
  }

  modifica(p: Proposta) { return this.router.navigate(['/oggi', 'nuovo'], { queryParams: { proposta: p.id, data: p.data } }); }

  async ignora(p: Proposta) {
    await this.esegui(() => this.proposteApi.ignora(p.id));
  }

  // --- Copia di una giornata ---

  async menu() {
    const buttons: { text: string; role?: string; data?: string; htmlAttributes?: Record<string, string> }[] = [];
    if (this.modificabile() && !this.futuro())
      buttons.push({ text: 'Copia un altro giorno…', data: 'altro', htmlAttributes: { 'data-testid': 'copia-altro-giorno' } });
    if (!this.eOggi() && !this.futuro() && this.interventi().length)
      buttons.push({ text: 'Copia su oggi', data: 'oggi', htmlAttributes: { 'data-testid': 'copia-su-oggi' } });
    buttons.push({ text: 'Annulla', role: 'cancel' });
    const s = await this.actionSheet.create({ header: this.etichetta(), buttons });
    await s.present();
    const scelta = (await s.onDidDismiss()).data as string | undefined;
    if (scelta === 'altro') await this.copiaAltroGiorno();
    else if (scelta === 'oggi') await this.copia(this.data(), oggiIso());
  }

  /** Sceglie una giornata precedente da copiare sulla giornata mostrata. */
  private async copiaAltroGiorno() {
    const ieri = spostaGiorni(this.data(), -1);
    const a = await this.alert.create({
      header: `Copia su ${this.etichetta().toLowerCase()}`,
      message: 'Scegli la giornata da copiare: note escluse.',
      inputs: [{ name: 'data', type: 'date', value: ieri, max: ieri, attributes: { 'data-testid': 'data-da-copiare' } }],
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Copia', role: 'confirm' }],
    });
    await a.present();
    const r = await a.onDidDismiss<{ values: { data: string } }>();
    const da = r.data?.values?.data;
    if (r.role === 'confirm' && da) await this.copia(da, this.data());
  }

  private async copia(da: string, a: string) {
    await this.esegui(async () => {
      const n = await this.api.copiaGiornata(da, a);
      await this.avvisa(n === 1 ? '1 intervento copiato' : `${n} interventi copiati`, 'success');
      if (a !== this.data()) await this.vaiA(a);
    });
  }

  /** Azione sul server, poi si ricarica la giornata; 409 (mese non modificabile) con un avviso esplicito. */
  private async esegui(azione: () => Promise<unknown>) {
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      const msg = messaggioErroreApi(e);
      if (e instanceof HttpErrorResponse && e.status === 409) {
        const a = await this.alert.create({ header: 'Non modificabile', message: msg, buttons: ['OK'] });
        await a.present();
      } else {
        await this.avvisa(msg, 'danger');
      }
    } finally {
      this.inCorso.set(false);
    }
    await this.carica();
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color, position: 'top' });
    await t.present();
  }
}

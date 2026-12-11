import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import {
  AlertController, IonButton, IonContent, IonInput, IonItem, IonLabel, IonList, IonListHeader, IonNote, IonProgressBar, IonRadio,
  IonRadioGroup, IonSelect,
  IonSelectOption, IonText, IonToggle, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { LogoAziendaService } from '../../core/logo-azienda.service';
import { Impostazioni, Sede } from '../../core/modelli';
import { ridimensionaLogo } from '../../core/ridimensiona-logo';
import { SessioneService } from '../../core/sessione.service';
import { numero } from '../anagrafiche/modali';
import { CampiIndirizzo } from '../anagrafiche/modali-clienti';
import { LogoAziendaComponent } from '../shell/logo-azienda.component';

/** Logo, dati dell'azienda, parametri di calcolo e sede (solo Amministratore). */
@Component({
  selector: 'app-impostazioni',
  imports: [
    FormsModule, IonContent, IonList, IonListHeader, IonItem, IonInput, IonSelect, IonSelectOption, IonToggle, IonButton,
    IonText, IonNote, IonProgressBar, IonRadio, IonRadioGroup, IonLabel, LogoAziendaComponent,
  ],
  styles: `.mappa { width: 100%; height: 200px; border: 0; border-radius: 8px; margin-top: 8px; }`,
  template: `
    <ion-content class="ion-padding">
      @if (azienda.corrente(); as c) {
        <ion-list lines="none" data-testid="sezione-logo">
          <ion-list-header>Logo</ion-list-header>
          <ion-item>
            <app-logo-azienda slot="start" [aziendaId]="c.id" [versione]="c.logoVersione" [nome]="c.ragioneSociale" />
            <ion-note>PNG, JPEG o WebP. Compare nell'intestazione, accanto al nome.</ion-note>
          </ion-item>
        </ion-list>
        <input #scegli type="file" accept="image/png,image/jpeg,image/webp" hidden (change)="caricaLogo(scegli)" data-testid="file-logo" />
        @if (erroreLogo()) { <ion-text color="danger"><p data-testid="errore-logo">{{ erroreLogo() }}</p></ion-text> }
        <ion-button fill="outline" (click)="scegli.click()" [disabled]="inCorso()" data-testid="carica-logo">Carica logo</ion-button>
        @if (c.logoVersione) {
          <ion-button fill="clear" color="danger" (click)="rimuoviLogo()" [disabled]="inCorso()" data-testid="rimuovi-logo">
            Rimuovi logo
          </ion-button>
        }
      }

      @if (form(); as f) {
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-list-header>Azienda</ion-list-header>
            <ion-item><ion-input label="Ragione sociale" labelPlacement="floating" name="rs" [(ngModel)]="f.ragioneSociale" required data-testid="campo-ragione-sociale" /></ion-item>
            <ion-item><ion-input label="Partita IVA" labelPlacement="floating" name="piva" inputmode="numeric" maxlength="11" [(ngModel)]="f.partitaIva" /></ion-item>

            <ion-list-header>Calcolo degli importi</ion-list-header>
            <ion-item>
              <ion-input label="Costo al km predefinito (€)" labelPlacement="floating" name="km" type="number" inputmode="decimal" min="0" step="0.001"
                [(ngModel)]="f.costoKmPredefinito" helperText="Vale per i mezzi senza un costo al km proprio" data-testid="campo-costo-km" />
            </ion-item>
            <ion-item>
              <ion-input label="Aliquota IVA (%)" labelPlacement="floating" name="iva" type="number" inputmode="decimal" min="0" step="0.01"
                [(ngModel)]="f.aliquotaIva" data-testid="campo-iva" />
            </ion-item>
            <ion-item>
              <ion-select label="Arrotondamento delle durate" name="arr" interface="popover" [(ngModel)]="f.arrotondamentoMinuti" data-testid="campo-arrotondamento">
                @for (m of passi; track m) { <ion-select-option [value]="m">{{ m }} minuti</ion-select-option> }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-toggle name="ar" [(ngModel)]="f.contaAndataRitorno">Conteggia andata e ritorno nelle trasferte</ion-toggle>
            </ion-item>

            <ion-list-header>Assenze e paghe</ion-list-header>
            <ion-item>
              <ion-input label="Ore di una giornata di lavoro" labelPlacement="floating" name="oreGiornata" type="number" inputmode="decimal"
                min="0.5" max="24" step="0.5" [(ngModel)]="f.oreGiornata" helperText="Quanto vale un'assenza a giornata intera nel prospetto ore"
                data-testid="campo-ore-giornata" />
            </ion-item>

            <ion-list-header>Lista lavori</ion-list-header>
            <ion-radio-group name="modalitaChiusuraLavori" [(ngModel)]="f.modalitaChiusuraLavori" data-testid="campo-modalita-chiusura">
              <ion-item>
                <ion-radio value="Totale" labelPlacement="end" justify="start" data-testid="modalita-totale">
                  <ion-label class="ion-text-wrap">Totale<p>Basta un'ora registrata per chiudere la voce</p></ion-label>
                </ion-radio>
              </ion-item>
              <ion-item>
                <ion-radio value="Parziale" labelPlacement="end" justify="start" data-testid="modalita-parziale">
                  <ion-label class="ion-text-wrap">Parziale<p>La voce si chiude quando le ore registrate raggiungono la stima; prima è Parziale</p></ion-label>
                </ion-radio>
              </ion-item>
            </ion-radio-group>
            <ion-item lines="none">
              <ion-note class="ion-text-wrap">
                Il cambio vale subito anche per le voci con ore già registrate: passando a Totale si chiudono tutte quelle con almeno
                un'ora registrata; tornando a Parziale tornano aperte.
              </ion-note>
            </ion-item>

            <ion-list-header>Promemoria</ion-list-header>
            <ion-item>
              <ion-input label="Orario del promemoria giornaliero" labelPlacement="floating" name="orarioPromemoria" type="time"
                [(ngModel)]="f.orarioPromemoria" helperText="Nei giorni lavorativi, a chi non ha ancora registrato nulla"
                data-testid="campo-orario-promemoria" />
            </ion-item>
          </ion-list>
          @if (errore()) { <ion-text color="danger"><p data-testid="errore">{{ errore() }}</p></ion-text> }
          <ion-button expand="block" type="submit" [disabled]="inCorso() || !f.ragioneSociale.trim()" data-testid="salva">Salva</ion-button>
        </form>
      }

      @if (sede(); as s) {
        <ion-list lines="full" class="ion-margin-top">
          <ion-list-header>Sede</ion-list-header>
          <ion-item lines="none"><ion-note>Le distanze dei clienti si calcolano da questo indirizzo.</ion-note></ion-item>
          <ion-item><ion-input label="Via e civico" labelPlacement="floating" maxlength="150" [(ngModel)]="campiSede.via" data-testid="sede-via" /></ion-item>
          <ion-item><ion-input label="CAP" labelPlacement="floating" inputmode="numeric" maxlength="5" [(ngModel)]="campiSede.cap" data-testid="sede-cap" /></ion-item>
          <ion-item><ion-input label="Comune" labelPlacement="floating" maxlength="80" [(ngModel)]="campiSede.comune" data-testid="sede-comune" /></ion-item>
          <ion-item><ion-input label="Provincia (sigla)" labelPlacement="floating" maxlength="2" [(ngModel)]="campiSede.provincia" data-testid="sede-provincia" /></ion-item>
          @if (s.via) {
            <ion-item lines="none" data-testid="sede-posizione">
              @if (s.latitudine !== null) {
                <ion-text color="success">Posizione trovata</ion-text>
              } @else {
                <ion-text color="danger">Posizione non trovata: controlla l'indirizzo</ion-text>
              }
            </ion-item>
          }
        </ion-list>
        @if (mappa(); as url) {
          <iframe class="mappa" [src]="url" title="Posizione della sede" loading="lazy" data-testid="sede-mappa"></iframe>
        }
        @if (erroreSede()) { <ion-text color="danger"><p data-testid="errore-sede">{{ erroreSede() }}</p></ion-text> }
        <ion-button expand="block" (click)="salvaSede()" [disabled]="inCorso() || !!avanzamento() || !campiSede.valido()" data-testid="salva-sede">
          Salva sede
        </ion-button>

        @if (avanzamento(); as a) {
          <div class="ion-margin-top" data-testid="ricalcolo">
            <p>Ricalcolate {{ a.fatte }} di {{ a.totale }}</p>
            <ion-progress-bar [value]="a.totale ? a.fatte / a.totale : 1" />
          </div>
        } @else if (s.daRicalcolare > 0 && s.latitudine !== null) {
          <ion-button expand="block" fill="outline" (click)="ricalcola()" data-testid="ricalcola-distanze">
            Ricalcola le distanze ({{ s.daRicalcolare }})
          </ion-button>
        }
      }
    </ion-content>`,
})
export class ImpostazioniPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly sessione = inject(SessioneService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly loghi = inject(LogoAziendaService);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly sanitizer = inject(DomSanitizer);
  readonly passi = [5, 10, 15, 30];
  readonly form = signal<Impostazioni | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly erroreLogo = signal('');
  /** Sostituibile nei test: jsdom non decodifica immagini. */
  ridimensiona = ridimensionaLogo;

  readonly sede = signal<Sede | null>(null);
  readonly campiSede = new CampiIndirizzo();
  readonly erroreSede = signal('');
  /** Ricalcolo guidato in corso: l'app chiede un blocco alla volta finché non ne restano. */
  readonly avanzamento = signal<{ fatte: number; totale: number } | null>(null);
  /** Anteprima OpenStreetMap (gratuita, senza chiave). */
  readonly mappa = computed<SafeResourceUrl | null>(() => {
    const s = this.sede();
    if (s?.latitudine == null || s.longitudine == null) return null;
    const [lat, lon] = [s.latitudine, s.longitudine];
    const bbox = [lon - 0.01, lat - 0.006, lon + 0.01, lat + 0.006].join(',');
    return this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://www.openstreetmap.org/export/embed.html?bbox=${bbox}&layer=mapnik&marker=${lat},${lon}`);
  });

  ionViewWillEnter() { void this.carica(); }

  async carica() {
    try {
      const [f, s] = await Promise.all([this.api.impostazioni(), this.api.sede()]);
      this.form.set(f);
      this.impostaSede(s);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async caricaLogo(campo: HTMLInputElement) {
    const file = campo.files?.[0];
    campo.value = ''; // così si può riscegliere lo stesso file
    if (!file) return;
    this.erroreLogo.set('');
    this.inCorso.set(true);
    try {
      let ridotto: Blob;
      try {
        ridotto = await this.ridimensiona(file);
      } catch {
        this.erroreLogo.set('Formati ammessi: PNG, JPEG, WebP');
        return;
      }
      await this.api.caricaLogo(ridotto);
      await this.logoCambiato('Logo caricato');
    } catch (e) {
      this.erroreLogo.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async rimuoviLogo() {
    const a = await this.alert.create({
      header: 'Rimuovere il logo?',
      message: "Nell'intestazione tornerà il logo dell'app.",
      buttons: [
        { text: 'Annulla', role: 'cancel', htmlAttributes: { 'data-testid': 'annulla-rimozione-logo' } },
        { text: 'Rimuovi', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-rimozione-logo' } },
      ],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    this.erroreLogo.set('');
    this.inCorso.set(true);
    try {
      await this.api.rimuoviLogo();
      await this.logoCambiato('Logo rimosso');
    } catch (e) {
      this.erroreLogo.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  /** `/me` riporta la nuova versione: intestazione e anteprima si aggiornano da sole. */
  private async logoCambiato(messaggio: string) {
    await this.loghi.invalida(this.azienda.aziendaId()!);
    // La modifica è già salvata: se il profilo non si rilegge, il logo si aggiornerà alla prossima apertura.
    await this.sessione.carica().catch(() => undefined);
    await (await this.toast.create({ message: messaggio, duration: 2000, position: 'top' })).present();
  }

  async salvaSede() {
    this.erroreSede.set('');
    this.inCorso.set(true);
    try {
      const { via, cap, comune, provincia } = this.campiSede.input();
      this.impostaSede(await this.api.salvaSede({ via, cap, comune, provincia }));
    } catch (e) {
      this.erroreSede.set(messaggioErroreApi(e));
      return;
    } finally {
      this.inCorso.set(false);
    }
    const s = this.sede()!;
    if (s.latitudine !== null && s.daRicalcolare > 0) await this.ricalcola();
  }

  /** Ricalcolo a blocchi: Cloud Run scala a zero, quindi è l'app a guidarlo fino a "rimanenti = 0". */
  async ricalcola() {
    this.erroreSede.set('');
    let fatte = 0;
    this.avanzamento.set({ fatte, totale: this.sede()?.daRicalcolare ?? 0 });
    try {
      for (;;) {
        const r = await this.api.ricalcolaDistanze(20);
        fatte += r.elaborati;
        this.avanzamento.set({ fatte, totale: fatte + r.rimanenti });
        if (r.rimanenti === 0 || r.elaborati === 0) break;
      }
      const t = await this.toast.create({ message: `Distanze ricalcolate: ${fatte}`, duration: 2000, position: 'top' });
      await t.present();
    } catch (e) {
      this.erroreSede.set(`Ricalcolo interrotto: ${messaggioErroreApi(e)}`);
    } finally {
      this.avanzamento.set(null);
      try { this.sede.set(await this.api.sede()); } catch { /* resta il conteggio precedente */ }
    }
  }

  private impostaSede(s: Sede) {
    this.sede.set(s);
    this.campiSede.carica(s);
  }

  async salva(f: Impostazioni) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      this.form.set(await this.api.salvaImpostazioni({
        ...f,
        ragioneSociale: f.ragioneSociale.trim(),
        partitaIva: f.partitaIva?.trim() || null,
        costoKmPredefinito: numero(f.costoKmPredefinito) ?? 0,
        aliquotaIva: numero(f.aliquotaIva) ?? 0,
        oreGiornata: numero(f.oreGiornata) ?? 8,
        // Il campo time restituisce "HH:mm"; vuoto = orario invariato.
        orarioPromemoria: f.orarioPromemoria ? f.orarioPromemoria.slice(0, 5) + ':00' : undefined,
      }));
      // Il nome dell'azienda compare nella barra: si rilegge /me se è cambiato.
      if (this.azienda.corrente()?.ragioneSociale !== this.form()!.ragioneSociale) await this.sessione.carica();
      const t = await this.toast.create({ message: 'Impostazioni salvate', duration: 2000, position: 'top' });
      await t.present();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}

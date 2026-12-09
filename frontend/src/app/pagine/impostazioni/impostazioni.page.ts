import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import {
  IonButton, IonContent, IonInput, IonItem, IonList, IonListHeader, IonNote, IonProgressBar, IonSelect,
  IonSelectOption, IonText, IonToggle, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { Impostazioni, Sede } from '../../core/modelli';
import { SessioneService } from '../../core/sessione.service';
import { numero } from '../anagrafiche/modali';
import { CampiIndirizzo } from '../anagrafiche/modali-clienti';

/** Dati dell'azienda, parametri di calcolo e sede (solo Amministratore). */
@Component({
  selector: 'app-impostazioni',
  imports: [
    FormsModule, IonContent, IonList, IonListHeader, IonItem, IonInput, IonSelect, IonSelectOption, IonToggle, IonButton,
    IonText, IonNote, IonProgressBar,
  ],
  styles: `.mappa { width: 100%; height: 200px; border: 0; border-radius: 8px; margin-top: 8px; }`,
  template: `
    <ion-content class="ion-padding">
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
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly toast = inject(ToastController);
  private readonly sanitizer = inject(DomSanitizer);
  readonly passi = [5, 10, 15, 30];
  readonly form = signal<Impostazioni | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);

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

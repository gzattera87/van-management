import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton, IonContent, IonInput, IonItem, IonList, IonListHeader, IonSelect, IonSelectOption, IonText,
  IonToggle, ToastController, ViewWillEnter,
} from '@ionic/angular';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { Impostazioni } from '../../core/modelli';
import { SessioneService } from '../../core/sessione.service';
import { numero } from '../anagrafiche/modali';

/** Dati dell'azienda e parametri di calcolo (solo Amministratore). */
@Component({
  selector: 'app-impostazioni',
  imports: [FormsModule, IonContent, IonList, IonListHeader, IonItem, IonInput, IonSelect, IonSelectOption, IonToggle, IonButton, IonText],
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
          </ion-list>
          @if (errore()) { <ion-text color="danger"><p data-testid="errore">{{ errore() }}</p></ion-text> }
          <ion-button expand="block" type="submit" [disabled]="inCorso() || !f.ragioneSociale.trim()" data-testid="salva">Salva</ion-button>
        </form>
      }
    </ion-content>`,
})
export class ImpostazioniPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly sessione = inject(SessioneService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly toast = inject(ToastController);
  readonly passi = [5, 10, 15, 30];
  readonly form = signal<Impostazioni | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  ionViewWillEnter() { void this.carica(); }

  async carica() {
    try {
      this.form.set(await this.api.impostazioni());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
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

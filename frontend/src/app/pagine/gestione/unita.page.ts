import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AlertController,
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonList,
  IonNote,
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
import { numero } from '../../core/formati';
import type { UnitaMisura, UnitaMisuraInput } from '../../core/modelli';

@Component({
  selector: 'app-unita',
  imports: [
    FormsModule,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonButton,
    IonText,
    IonNote,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-back-button defaultHref="/gestione/unita-misura" text="Unità di misura" />
        </ion-buttons>
        <ion-title>{{ unita()?.sigla ?? 'Nuova unità' }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (form(); as f) {
        @if (sistema()) {
          <ion-note data-testid="di-sistema">È l'unità delle ore: non si modifica e non si elimina.</ion-note>
        }
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Sigla"
                labelPlacement="floating"
                name="sigla"
                maxlength="15"
                [(ngModel)]="f.sigla"
                [disabled]="sistema()"
                required
                data-testid="campo-sigla"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Descrizione"
                labelPlacement="floating"
                name="descrizione"
                maxlength="60"
                [(ngModel)]="f.descrizione"
                [disabled]="sistema()"
                data-testid="campo-descrizione"
              />
            </ion-item>
            <ion-item>
              <ion-select
                label="Decimali nelle quantità"
                name="decimali"
                interface="popover"
                [(ngModel)]="f.decimali"
                [disabled]="sistema()"
                data-testid="campo-decimali"
              >
                @for (n of decimali; track n) {
                  <ion-select-option [value]="n">{{ n }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-input
                label="Ordine (vuoto: in fondo)"
                labelPlacement="floating"
                name="ordine"
                type="number"
                min="0"
                step="1"
                [(ngModel)]="f.ordine"
                [disabled]="sistema()"
                data-testid="campo-ordine"
              />
            </ion-item>
            @if (unita() && !sistema()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" data-testid="campo-attivo"
                  >Attiva</ion-toggle
                ></ion-item
              >
            }
          </ion-list>
          @if (!sistema()) {
            <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
            @if (unita()) {
              <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
                Elimina
              </ion-button>
            }
          }
        </form>
      }
    </ion-content>
  `,
})
export class UnitaPage implements OnInit {
  private readonly api = inject(AnagraficheService);
  private readonly router = inject(Router);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  /** Parametro della rotta; assente per una nuova unità. */
  readonly id = input<string>();
  readonly decimali = [0, 1, 2, 3];
  readonly unita = signal<UnitaMisura | null>(null);
  readonly form = signal<UnitaMisuraInput | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  sistema(): boolean {
    return this.unita()?.sistema ?? false;
  }

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    if (!id) {
      this.form.set({ sigla: '', descrizione: null, decimali: 0, attivo: true });
      return;
    }
    try {
      const u = await this.api.unita(id);
      this.unita.set(u);
      const { sigla, descrizione, decimali, ordine, attivo } = u;
      this.form.set({ sigla, descrizione, decimali, ordine, attivo });
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async salva(f: UnitaMisuraInput): Promise<void> {
    await this.esegui(async () => {
      await this.api.salvaUnita({ ...f, ordine: numero(f.ordine) ?? undefined }, this.unita()?.id);
      await this.avvisa('Unità salvata');
      await this.tornaAllElenco();
    });
  }

  async elimina(): Promise<void> {
    const u = this.unita()!;
    const a = await this.alert.create({
      header: `Eliminare l'unità ${u.sigla}?`,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Elimina', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma' } },
      ],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    await this.esegui(async () => {
      const disattivata = await this.api.eliminaUnita(u.id);
      await this.avvisa(disattivata ? 'Unità in uso: è stata disattivata' : 'Unità eliminata');
      await this.tornaAllElenco();
    });
  }

  private tornaAllElenco() {
    return this.router.navigateByUrl('/gestione/unita-misura');
  }

  private async esegui(azione: () => Promise<void>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string): Promise<void> {
    await (await this.toast.create({ message, duration: 2000, position: 'top' })).present();
  }
}

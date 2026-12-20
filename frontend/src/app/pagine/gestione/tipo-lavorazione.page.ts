import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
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
} from '@ionic/angular';

import { ArticoliService } from '../../core/articoli.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { numero } from '../../core/formati';
import type { AliquotaIva, LavorazioneInput, TipoLavorazione } from '../../core/modelli';
import { Scheda } from '../../shared/scheda';

/** L'Ufficio la legge soltanto: modifica e crea l'Amministratore. */
@Component({
  selector: 'app-tipo-lavorazione',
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
          <ion-back-button defaultHref="/gestione/tipi-lavorazione" text="Lavorazioni" />
        </ion-buttons>
        <ion-title>{{ lavorazione()?.nome ?? 'Nuova lavorazione' }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (form(); as f) {
        @if (!modificabile()) {
          <ion-note data-testid="sola-lettura">Solo l'Amministratore può modificare le lavorazioni.</ion-note>
        }
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Nome"
                labelPlacement="floating"
                name="nome"
                maxlength="60"
                [(ngModel)]="f.nome"
                [disabled]="!modificabile()"
                required
                data-testid="campo-nome"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Tariffa oraria di vendita (€)"
                labelPlacement="floating"
                name="tariffaOraria"
                type="number"
                min="0"
                step="0.01"
                inputmode="decimal"
                [(ngModel)]="f.tariffaOraria"
                [disabled]="!modificabile()"
                data-testid="campo-tariffa"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Costo orario standard (€)"
                labelPlacement="floating"
                name="costoOrarioStandard"
                type="number"
                min="0"
                step="0.0001"
                inputmode="decimal"
                [(ngModel)]="f.costoOrarioStandard"
                [disabled]="!modificabile()"
                data-testid="campo-costo"
              />
            </ion-item>
            <ion-item>
              <ion-select
                label="Aliquota IVA"
                name="aliquotaIvaId"
                interface="popover"
                [(ngModel)]="f.aliquotaIvaId"
                [disabled]="!modificabile()"
              >
                @for (a of aliquoteScelta(); track a.id) {
                  <ion-select-option [value]="a.id">{{ a.descrizione }}</ion-select-option>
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
                [disabled]="!modificabile()"
              />
            </ion-item>
            @if (lavorazione()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" [disabled]="!modificabile()"
                  >Attiva</ion-toggle
                ></ion-item
              >
            }
          </ion-list>
          @if (modificabile()) {
            <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
            @if (lavorazione()) {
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
export class TipoLavorazionePage extends Scheda implements OnInit {
  private readonly api = inject(ArticoliService);
  private readonly router = inject(Router);
  readonly modificabile = inject(AziendaCorrenteService).amministratore;

  readonly id = input<string>();
  readonly lavorazione = signal<TipoLavorazione | null>(null);
  readonly form = signal<LavorazioneInput | null>(null);
  private readonly aliquote = signal<AliquotaIva[]>([]);
  readonly aliquoteScelta = computed(() =>
    this.aliquote().filter((a) => a.attivo || a.id === this.lavorazione()?.aliquotaIvaId),
  );

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    await this.esegui(async () => {
      const [aliquote, lavorazione] = await Promise.all([
        this.api.tutteLeAliquote(),
        id ? this.api.lavorazione(id) : null,
      ]);
      this.aliquote.set(aliquote);
      this.lavorazione.set(lavorazione);
      this.form.set(
        lavorazione
          ? { ...lavorazione }
          : {
              nome: '',
              tariffaOraria: 0,
              costoOrarioStandard: 0,
              aliquotaIvaId: aliquote.find((a) => a.predefinita)?.id ?? 0,
              attivo: true,
            },
      );
    });
  }

  async salva(f: LavorazioneInput): Promise<void> {
    await this.esegui(async () => {
      await this.api.salvaLavorazione(
        {
          ...f,
          tariffaOraria: numero(f.tariffaOraria) as number,
          costoOrarioStandard: numero(f.costoOrarioStandard) as number,
          ordine: numero(f.ordine) ?? undefined,
        },
        this.lavorazione()?.id,
      );
      await this.avvisa('Lavorazione salvata');
      await this.router.navigateByUrl('/gestione/tipi-lavorazione');
    });
  }

  async elimina(): Promise<void> {
    const l = this.lavorazione()!;
    if (!(await this.conferma(`Eliminare la lavorazione ${l.nome}?`))) return;
    await this.esegui(async () => {
      const disattivata = await this.api.eliminaLavorazione(l.id);
      await this.avvisa(disattivata ? 'Lavorazione in uso: è stata disattivata' : 'Lavorazione eliminata');
      await this.router.navigateByUrl('/gestione/tipi-lavorazione');
    });
  }
}

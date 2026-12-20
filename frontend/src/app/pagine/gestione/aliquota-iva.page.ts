import { Component, inject, input, signal, type OnInit } from '@angular/core';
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
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import { ArticoliService } from '../../core/articoli.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { numero } from '../../core/formati';
import type { AliquotaInput, AliquotaIva } from '../../core/modelli';
import { Scheda } from '../../shared/scheda';

/** L'Ufficio la legge soltanto: modifica e crea l'Amministratore. */
@Component({
  selector: 'app-aliquota-iva',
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
    IonToggle,
    IonButton,
    IonText,
    IonNote,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-back-button defaultHref="/gestione/aliquote-iva" text="Aliquote IVA" />
        </ion-buttons>
        <ion-title>{{ aliquota()?.descrizione ?? 'Nuova aliquota' }}</ion-title>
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
          <ion-note data-testid="sola-lettura">Solo l'Amministratore può modificare le aliquote.</ion-note>
        }
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Codice"
                labelPlacement="floating"
                name="codice"
                maxlength="10"
                [(ngModel)]="f.codice"
                [disabled]="!modificabile()"
                required
                data-testid="campo-codice"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Descrizione"
                labelPlacement="floating"
                name="descrizione"
                maxlength="60"
                [(ngModel)]="f.descrizione"
                [disabled]="!modificabile()"
                required
                data-testid="campo-descrizione"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Percentuale"
                labelPlacement="floating"
                name="percentuale"
                type="number"
                min="0"
                max="100"
                step="0.01"
                inputmode="decimal"
                [(ngModel)]="f.percentuale"
                [disabled]="!modificabile()"
                data-testid="campo-percentuale"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Natura (solo con percentuale 0, es. N4)"
                labelPlacement="floating"
                name="natura"
                maxlength="4"
                [(ngModel)]="f.natura"
                [disabled]="!modificabile()"
                data-testid="campo-natura"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Riferimento normativo"
                labelPlacement="floating"
                name="riferimentoNormativo"
                maxlength="100"
                [(ngModel)]="f.riferimentoNormativo"
                [disabled]="!modificabile()"
              />
            </ion-item>
            <ion-item>
              <ion-toggle
                name="predefinita"
                [(ngModel)]="f.predefinita"
                [disabled]="!modificabile() || (aliquota()?.predefinita ?? false)"
                data-testid="campo-predefinita"
                >Predefinita per i nuovi articoli</ion-toggle
              >
            </ion-item>
            @if (aliquota()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" [disabled]="!modificabile()"
                  >Attiva</ion-toggle
                ></ion-item
              >
            }
          </ion-list>
          @if (modificabile()) {
            <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
            @if (aliquota()) {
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
export class AliquotaIvaPage extends Scheda implements OnInit {
  private readonly api = inject(ArticoliService);
  private readonly router = inject(Router);
  readonly modificabile = inject(AziendaCorrenteService).amministratore;

  readonly id = input<string>();
  readonly aliquota = signal<AliquotaIva | null>(null);
  readonly form = signal<AliquotaInput | null>(null);

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    await this.esegui(async () => {
      const aliquota = id ? await this.api.aliquota(id) : null;
      this.aliquota.set(aliquota);
      this.form.set(
        aliquota
          ? { ...aliquota }
          : {
              codice: '',
              descrizione: '',
              percentuale: 22,
              natura: null,
              riferimentoNormativo: null,
              predefinita: false,
              attivo: true,
            },
      );
    });
  }

  async salva(f: AliquotaInput): Promise<void> {
    await this.esegui(async () => {
      await this.api.salvaAliquota(
        { ...f, percentuale: numero(f.percentuale) as number, natura: f.natura?.trim() || null },
        this.aliquota()?.id,
      );
      await this.avvisa('Aliquota salvata');
      await this.router.navigateByUrl('/gestione/aliquote-iva');
    });
  }

  async elimina(): Promise<void> {
    const a = this.aliquota()!;
    if (!(await this.conferma(`Eliminare ${a.descrizione}?`))) return;
    await this.esegui(async () => {
      const disattivata = await this.api.eliminaAliquota(a.id);
      await this.avvisa(disattivata ? 'Aliquota in uso: è stata disattivata' : 'Aliquota eliminata');
      await this.router.navigateByUrl('/gestione/aliquote-iva');
    });
  }
}

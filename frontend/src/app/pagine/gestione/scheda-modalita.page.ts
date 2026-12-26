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
  IonSelect,
  IonSelectOption,
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import {
  CODICI_PAGAMENTO,
  PagamentiService,
  type ModalitaInput,
  type ModalitaPagamento,
} from '../../core/pagamenti.service';
import { Scheda } from '../../shared/scheda';

/** L'Ufficio la legge soltanto: modifica e crea l'Amministratore. */
@Component({
  selector: 'app-scheda-modalita',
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
          <ion-back-button defaultHref="/gestione/modalita-pagamento" text="Modalità di pagamento" />
        </ion-buttons>
        <ion-title>{{ modalita()?.nome ?? 'Nuova modalità' }}</ion-title>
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
          <ion-note data-testid="sola-lettura">Solo l'Amministratore può modificare le modalità.</ion-note>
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
              <ion-select
                label="Codice nella fattura elettronica"
                labelPlacement="floating"
                interface="popover"
                name="codice"
                [(ngModel)]="f.codice"
                [disabled]="!modificabile()"
                data-testid="campo-codice"
              >
                @for (c of codici; track c[0]) {
                  <ion-select-option [value]="c[0]">{{ c[0] }} {{ c[1] }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-toggle
                name="predefinita"
                [(ngModel)]="f.predefinita"
                [disabled]="!modificabile() || (modalita()?.predefinita ?? false)"
                data-testid="campo-predefinita"
                >Predefinita</ion-toggle
              >
            </ion-item>
            @if (modalita()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" [disabled]="!modificabile()"
                  >Attiva</ion-toggle
                ></ion-item
              >
            }
          </ion-list>
          @if (modificabile()) {
            <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
            @if (modalita()) {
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
export class SchedaModalitaPage extends Scheda implements OnInit {
  private readonly api = inject(PagamentiService);
  private readonly router = inject(Router);
  readonly modificabile = inject(AziendaCorrenteService).amministratore;

  readonly codici = Object.entries(CODICI_PAGAMENTO);

  readonly id = input<string>();
  readonly modalita = signal<ModalitaPagamento | null>(null);
  readonly form = signal<ModalitaInput | null>(null);

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    await this.esegui(async () => {
      const modalita = id ? await this.api.unaModalita(id) : null;
      this.modalita.set(modalita);
      this.form.set(modalita ? { ...modalita } : { nome: '', codice: 'MP05', predefinita: false, attivo: true });
    });
  }

  async salva(f: ModalitaInput): Promise<void> {
    await this.esegui(async () => {
      await this.api.salvaModalita(f, this.modalita()?.id);
      await this.avvisa('Modalità salvata');
      await this.router.navigateByUrl('/gestione/modalita-pagamento');
    });
  }

  async elimina(): Promise<void> {
    const m = this.modalita()!;
    if (!(await this.conferma(`Eliminare ${m.nome}?`))) return;
    await this.esegui(async () => {
      const disattivata = await this.api.eliminaModalita(m.id);
      await this.avvisa(disattivata ? 'Modalità in uso: è stata disattivata' : 'Modalità eliminata');
      await this.router.navigateByUrl('/gestione/modalita-pagamento');
    });
  }
}

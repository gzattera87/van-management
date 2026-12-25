import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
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
  IonNote,
  IonSelect,
  IonSelectOption,
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
  type ViewWillEnter,
} from '@ionic/angular';

import { ArticoliService, alberoCategorie } from '../../core/articoli.service';
import { numero } from '../../core/formati';
import type { CategoriaArticolo, CategoriaInput } from '../../core/modelli';
import { Scheda } from '../../shared/scheda';

/** Categorie su due livelli: l'albero e, sotto, il modulo per aggiungerne o modificarne una. */
@Component({
  selector: 'app-categorie',
  imports: [
    FormsModule,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonNote,
    IonItem,
    IonLabel,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonBadge,
    IonButton,
    IonText,
  ],
  styles: `
    .figlia {
      --padding-start: 40px;
    }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
        </ion-buttons>
        <ion-title>Categorie di articolo</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <ion-button fill="outline" routerLink="/gestione/importa/categorie" data-testid="importa-excel">
        Importa da Excel
      </ion-button>
      <ion-toggle [checked]="disattivate()" (ionChange)="mostraDisattivate($event.detail.checked)"
        >Mostra disattivate</ion-toggle
      >
      <ion-list>
        @for (c of albero(); track c.id) {
          <ion-item [class.figlia]="c.categoriaPadreId !== null" data-testid="categoria">
            <ion-label>{{ c.nome }}</ion-label>
            <ion-note slot="end" data-testid="prefisso">{{ c.prefisso }}</ion-note>
            @if (c.attivo) {
              <ion-button slot="end" fill="clear" (click)="modifica(c)" data-testid="modifica">Modifica</ion-button>
              <ion-button slot="end" fill="clear" color="danger" (click)="elimina(c)">Elimina</ion-button>
            } @else {
              <ion-badge slot="end" color="medium">Disattivata</ion-badge>
              <ion-button slot="end" fill="outline" (click)="riattiva(c)">Riattiva</ion-button>
            }
          </ion-item>
        } @empty {
          <ion-item><ion-label>Nessuna categoria.</ion-label></ion-item>
        }
      </ion-list>

      <h2>{{ inModifica() ? 'Modifica categoria' : 'Nuova categoria' }}</h2>
      <form (ngSubmit)="salva()">
        <ion-list lines="full">
          <ion-item>
            <ion-input
              label="Nome"
              labelPlacement="floating"
              name="nome"
              maxlength="60"
              [(ngModel)]="form.nome"
              required
              data-testid="campo-nome"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Prefisso del codice articolo"
              labelPlacement="floating"
              name="prefisso"
              maxlength="6"
              autocapitalize="characters"
              [ngModel]="form.prefisso"
              (ionInput)="scriviPrefisso($event)"
              [readonly]="bloccato()"
              required
              data-testid="campo-prefisso"
            />
          </ion-item>
          @if (bloccato()) {
            <ion-item>
              <ion-note data-testid="prefisso-bloccato"
                >Il prefisso è già in un codice articolo e non si può più cambiare.</ion-note
              >
            </ion-item>
          }
          <ion-item>
            <ion-select
              label="Sotto la categoria"
              name="categoriaPadreId"
              interface="popover"
              [(ngModel)]="form.categoriaPadreId"
              data-testid="campo-padre"
            >
              <ion-select-option [value]="null">Nessuna (primo livello)</ion-select-option>
              @for (p of superiori(); track p.id) {
                <ion-select-option [value]="p.id">{{ p.nome }}</ion-select-option>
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
              [(ngModel)]="form.ordine"
            />
          </ion-item>
        </ion-list>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
        @if (inModifica()) {
          <ion-button fill="clear" (click)="annulla()">Annulla</ion-button>
        }
      </form>
    </ion-content>
  `,
})
export class CategoriePage extends Scheda implements ViewWillEnter {
  private readonly api = inject(ArticoliService);

  private readonly categorie = signal<CategoriaArticolo[]>([]);
  readonly disattivate = signal(false);
  readonly inModifica = signal<CategoriaArticolo | null>(null);
  readonly albero = computed(() => alberoCategorie(this.categorie()));
  readonly superiori = computed(() =>
    this.categorie().filter((c) => c.categoriaPadreId === null && c.attivo && c.id !== this.inModifica()?.id),
  );
  readonly bloccato = computed(() => this.inModifica()?.prefissoModificabile === false);
  form: CategoriaInput = vuota();

  ionViewWillEnter(): Promise<boolean> {
    return this.ricarica();
  }

  mostraDisattivate(si: boolean): void {
    this.disattivate.set(si);
    void this.ricarica();
  }

  modifica(c: CategoriaArticolo): void {
    this.inModifica.set(c);
    const { nome, prefisso, categoriaPadreId, ordine, attivo } = c;
    this.form = { nome, prefisso, categoriaPadreId, ordine, attivo };
  }

  annulla(): void {
    this.inModifica.set(null);
    this.form = vuota();
  }

  /** Maiuscolo già mentre si scrive, come lo salva il server. */
  scriviPrefisso(evento: Event): void {
    const campo = evento.target as HTMLIonInputElement;
    this.form.prefisso = String(campo.value ?? '').toUpperCase();
    campo.value = this.form.prefisso;
  }

  async salva(): Promise<void> {
    const riuscito = await this.esegui(async () => {
      await this.api.salvaCategoria(
        { ...this.form, ordine: numero(this.form.ordine) ?? undefined },
        this.inModifica()?.id,
      );
      this.annulla();
    });
    if (riuscito) await this.ricarica();
  }

  async elimina(c: CategoriaArticolo): Promise<void> {
    if (!(await this.conferma(`Eliminare la categoria ${c.nome}?`))) return;
    const riuscito = await this.esegui(async () => {
      const disattivata = await this.api.eliminaCategoria(c.id);
      await this.avvisa(disattivata ? 'Categoria in uso: è stata disattivata' : 'Categoria eliminata');
      if (this.inModifica()?.id === c.id) this.annulla();
    });
    if (riuscito) await this.ricarica();
  }

  async riattiva(c: CategoriaArticolo): Promise<void> {
    const { nome, prefisso, categoriaPadreId, ordine } = c;
    const riuscito = await this.esegui(async () => {
      await this.api.salvaCategoria({ nome, prefisso, categoriaPadreId, ordine, attivo: true }, c.id);
    });
    if (riuscito) await this.ricarica();
  }

  private ricarica(): Promise<boolean> {
    return this.esegui(async () => this.categorie.set(await this.api.categorie(this.disattivate())));
  }
}

function vuota(): CategoriaInput {
  return { nome: '', prefisso: '', categoriaPadreId: null, attivo: true };
}

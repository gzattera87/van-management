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
  IonTextarea,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import { ArticoliService, alberoCategorie } from '../../core/articoli.service';
import { numero } from '../../core/formati';
import type { AliquotaIva, Articolo, ArticoloInput, CategoriaArticolo, UnitaMisura } from '../../core/modelli';
import { TIPI_ARTICOLO } from '../../core/modelli';
import { ArticoliSimiliComponent } from '../../shared/articoli-simili.component';
import { Scheda } from '../../shared/scheda';
import { DistintaArticoloComponent } from './distinta-articolo.component';
import { FornitoriArticoloComponent } from './fornitori-articolo.component';
import { UsatoInComponent } from './usato-in.component';

@Component({
  selector: 'app-articolo',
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
    IonTextarea,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonButton,
    IonText,
    IonNote,
    FornitoriArticoloComponent,
    DistintaArticoloComponent,
    UsatoInComponent,
    ArticoliSimiliComponent,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/gestione/articoli" text="Articoli" /></ion-buttons>
        <ion-title>{{ articolo()?.codice ?? 'Nuovo articolo' }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (form(); as f) {
        @if (articolo(); as a) {
          <p data-testid="margine">
            Margine:
            @if (a.margine === null) {
              <ion-note>non disponibile</ion-note>
            } @else {
              <ion-text [color]="a.margine < 0 ? 'danger' : undefined">
                <strong>{{ percentuale(a.margine) }}</strong>
              </ion-text>
            }
          </p>
        }
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              @if (articolo(); as a) {
                <ion-input
                  label="Codice"
                  labelPlacement="floating"
                  [value]="a.codice"
                  [readonly]="true"
                  data-testid="campo-codice"
                />
              } @else {
                <ion-note data-testid="nota-codice">Il codice viene assegnato al salvataggio.</ion-note>
              }
            </ion-item>
            <ion-item>
              <ion-input
                label="Descrizione"
                labelPlacement="floating"
                name="descrizione"
                maxlength="200"
                [(ngModel)]="f.descrizione"
                required
                data-testid="campo-descrizione"
              />
            </ion-item>
            @if (!articolo()) {
              <app-articoli-simili [descrizione]="f.descrizione" />
            }
            <ion-item>
              <ion-textarea
                label="Descrizione estesa (per il preventivo)"
                labelPlacement="floating"
                name="descrizioneEstesa"
                maxlength="2000"
                [autoGrow]="true"
                [(ngModel)]="f.descrizioneEstesa"
              />
            </ion-item>
            <ion-item>
              <ion-select label="Tipo" name="tipo" interface="popover" [(ngModel)]="f.tipo" data-testid="campo-tipo">
                @for (t of tipi; track t) {
                  <ion-select-option [value]="t">{{ t }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-select
                label="Categoria"
                name="categoriaId"
                interface="popover"
                [(ngModel)]="f.categoriaId"
                data-testid="campo-categoria"
              >
                <!-- Obbligatoria: senza può restare solo un articolo che non l'ha mai avuta. -->
                @if (articolo() && articolo()!.categoriaId === null) {
                  <ion-select-option [value]="null">Nessuna</ion-select-option>
                }
                @for (c of categorieScelta(); track c.id) {
                  <ion-select-option [value]="c.id">{{ c.etichetta }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-select
                label="Unità di misura"
                name="unitaMisuraId"
                interface="popover"
                [(ngModel)]="f.unitaMisuraId"
                data-testid="campo-unita"
              >
                @for (u of unitaScelta(); track u.id) {
                  <ion-select-option [value]="u.id">{{ u.sigla }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-input
                label="Prezzo base (€)"
                labelPlacement="floating"
                name="prezzoListino"
                type="number"
                min="0"
                step="0.01"
                inputmode="decimal"
                [(ngModel)]="f.prezzoListino"
                required
                data-testid="campo-prezzo"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Costo (€, vuoto: sconosciuto)"
                labelPlacement="floating"
                name="costo"
                type="number"
                min="0"
                step="0.0001"
                inputmode="decimal"
                [(ngModel)]="f.costo"
                data-testid="campo-costo"
              />
            </ion-item>
            <ion-item>
              <ion-select
                label="Aliquota IVA"
                name="aliquotaIvaId"
                interface="popover"
                [(ngModel)]="f.aliquotaIvaId"
                data-testid="campo-aliquota"
              >
                @for (a of aliquoteScelta(); track a.id) {
                  <ion-select-option [value]="a.id">{{ a.descrizione }}</ion-select-option>
                }
              </ion-select>
            </ion-item>
            <ion-item>
              <ion-input
                label="Peso (kg)"
                labelPlacement="floating"
                name="pesoKg"
                type="number"
                min="0"
                step="0.001"
                inputmode="decimal"
                [(ngModel)]="f.pesoKg"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Codice a barre"
                labelPlacement="floating"
                name="codiceBarre"
                maxlength="30"
                [(ngModel)]="f.codiceBarre"
              />
            </ion-item>
            @if (f.tipo === 'Materiale') {
              <ion-item>
                <ion-toggle name="gestitoAMagazzino" [(ngModel)]="f.gestitoAMagazzino" data-testid="campo-magazzino"
                  >Gestito a magazzino</ion-toggle
                >
              </ion-item>
              @if (f.gestitoAMagazzino) {
                <ion-item>
                  <ion-input
                    label="Scorta minima"
                    labelPlacement="floating"
                    name="scortaMinima"
                    type="number"
                    min="0"
                    step="0.001"
                    inputmode="decimal"
                    [(ngModel)]="f.scortaMinima"
                  />
                </ion-item>
              }
            }
            @if (articolo()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" data-testid="campo-attivo"
                  >Attivo</ion-toggle
                ></ion-item
              >
            }
          </ion-list>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          @if (articolo()) {
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina">
              Elimina
            </ion-button>
          }
        </form>
        @if (articolo(); as a) {
          @for (id of [a.id]; track id) {
            @if (a.tipo === 'Assieme') {
              <app-distinta-articolo
                [articoloId]="id"
                [listino]="a.prezzoListino"
                (nuovoListino)="aggiornaListino($event)"
              />
            }
            <app-fornitori-articolo [articoloId]="id" [costo]="a.costo" (nuovoCosto)="aggiornaCosto($event)" />
            <app-usato-in [articoloId]="id" />
          }
        }
      }
    </ion-content>
  `,
})
export class ArticoloPage extends Scheda implements OnInit {
  private readonly api = inject(ArticoliService);
  private readonly router = inject(Router);

  /** Parametro della rotta; assente per un nuovo articolo. */
  readonly id = input<string>();
  readonly tipi = TIPI_ARTICOLO;
  readonly articolo = signal<Articolo | null>(null);
  readonly form = signal<ArticoloInput | null>(null);
  private readonly categorie = signal<CategoriaArticolo[]>([]);
  private readonly unita = signal<UnitaMisura[]>([]);
  private readonly aliquote = signal<AliquotaIva[]>([]);

  // Si scelgono solo elementi attivi, più quello che l'articolo usa già.
  readonly categorieScelta = computed(() =>
    alberoCategorie(this.categorie()).filter((c) => c.attivo || c.id === this.articolo()?.categoriaId),
  );
  readonly unitaScelta = computed(() =>
    this.unita().filter((u) => u.attivo || u.id === this.articolo()?.unitaMisuraId),
  );
  readonly aliquoteScelta = computed(() =>
    this.aliquote().filter((a) => a.attivo || a.id === this.articolo()?.aliquotaIvaId),
  );

  percentuale(v: number): string {
    return `${v.toLocaleString('it-IT', { minimumFractionDigits: 2 })}%`;
  }

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    await this.esegui(async () => {
      const [categorie, unita, aliquote, articolo] = await Promise.all([
        this.api.categorie(true),
        this.api.tutteLeUnita(),
        this.api.tutteLeAliquote(),
        id ? this.api.articolo(id) : null,
      ]);
      this.categorie.set(categorie);
      this.unita.set(unita);
      this.aliquote.set(aliquote);
      if (articolo) this.mostra(articolo);
      else
        this.form.set({
          descrizione: '',
          descrizioneEstesa: null,
          tipo: 'Materiale',
          categoriaId: null,
          unitaMisuraId: unita.find((u) => u.attivo && u.sigla === 'pz')?.id ?? 0,
          prezzoListino: null as unknown as number,
          costo: null,
          aliquotaIvaId: aliquote.find((a) => a.predefinita)?.id ?? 0,
          pesoKg: null,
          codiceBarre: null,
          gestitoAMagazzino: false,
          scortaMinima: null,
          attivo: true,
        });
    });
  }

  async salva(f: ArticoloInput): Promise<void> {
    await this.esegui(async () => {
      const materiale = f.tipo === 'Materiale';
      const salvato = await this.api.salvaArticolo(
        {
          ...f,
          prezzoListino: numero(f.prezzoListino) as number,
          costo: numero(f.costo),
          pesoKg: numero(f.pesoKg),
          gestitoAMagazzino: materiale && f.gestitoAMagazzino,
          scortaMinima: materiale ? numero(f.scortaMinima) : null,
        },
        this.articolo()?.id,
      );
      const nuovo = !this.articolo();
      this.mostra(salvato);
      await this.avvisa('Articolo salvato');
      // Si resta sulla scheda, così si vede il margine calcolato.
      if (nuovo) await this.router.navigate(['/gestione/articoli', salvato.id], { replaceUrl: true });
    });
  }

  /** Aggiorna solo il costo, partendo dall'articolo salvato. */
  aggiornaCosto(costo: number): Promise<void> {
    return this.aggiornaCampo({ costo }, 'Costo aggiornato');
  }

  /** Il prezzo suggerito dalla distinta, accettato dall'utente. */
  aggiornaListino(prezzoListino: number): Promise<void> {
    return this.aggiornaCampo({ prezzoListino }, 'Prezzo base aggiornato');
  }

  private async aggiornaCampo(modifica: Partial<ArticoloInput>, messaggio: string): Promise<void> {
    const { id, codice: _codice, categoria: _categoria, unita: _unita, margine: _margine, ...campi } = this.articolo()!;
    await this.esegui(async () => {
      this.mostra(await this.api.salvaArticolo({ ...campi, ...modifica }, id));
      await this.avvisa(messaggio);
    });
  }

  async elimina(): Promise<void> {
    const a = this.articolo()!;
    if (!(await this.conferma(`Eliminare l'articolo ${a.codice}?`))) return;
    await this.esegui(async () => {
      const disattivato = await this.api.eliminaArticolo(a.id);
      await this.avvisa(disattivato ? 'Articolo in uso: è stato disattivato' : 'Articolo eliminato');
      await this.router.navigateByUrl('/gestione/articoli');
    });
  }

  private mostra(a: Articolo): void {
    this.articolo.set(a);
    const { id: _id, codice: _codice, categoria: _categoria, unita: _unita, margine: _margine, ...campi } = a;
    this.form.set(campi);
  }
}

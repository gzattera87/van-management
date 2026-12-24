import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { FascicoloService, type DatiModello, type ModelloElenco, type VoceModello } from '../../core/fascicolo.service';
import { dataIt } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

const VOCE = (): VoceModello => ({ titolo: '', obbligatoria: true, descrizione: null, riferimento: null });

/** Modelli di fascicolo: l'elenco dei documenti per tipo di pratica. */
@Component({
  selector: 'app-modelli-fascicolo',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/configurazione">← Configurazione</a>
      <h1>Modelli di fascicolo</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <ul class="elenco">
        @for (m of modelli(); track m.id) {
          <li data-testid="modello">
            <button type="button" class="link" (click)="apri(m.id)">{{ m.nome }}</button>
            · {{ m.numeroVoci }} voci ·
            @if (m.confermatoIl) {
              confermato il {{ data(m.confermatoIl) }}
            } @else {
              <ion-text color="warning">da confermare con il tecnico</ion-text>
            }
            @if (!m.attivo) {
              · disattivato
            }
          </li>
        }
      </ul>
      @if (amministratore() && !form()) {
        <ion-button fill="outline" (click)="nuovo()" data-testid="modello-nuovo">Nuovo modello</ion-button>
      }

      @if (form(); as f) {
        <form (ngSubmit)="salva()" data-testid="modello-form">
          <fieldset [disabled]="!amministratore()">
            <label>
              Nome
              <input name="nome" maxlength="60" [(ngModel)]="f.nome" data-testid="modello-nome" />
            </label>
            <label>
              Descrizione
              <input name="descrizione" maxlength="500" [(ngModel)]="f.descrizione" />
            </label>
            <label class="scelta">
              <input type="checkbox" name="confermato" [(ngModel)]="f.confermato" data-testid="modello-confermato" />
              Confermato con il tecnico delle pratiche
            </label>
            <label class="scelta"> <input type="checkbox" name="attivo" [(ngModel)]="f.attivo" /> Attivo </label>

            <h2>Voci</h2>
            @for (v of f.voci; track v; let i = $index) {
              <div class="voce" data-testid="modello-voce">
                <label class="largo">
                  Titolo
                  <input
                    [name]="'titolo' + i"
                    maxlength="150"
                    [(ngModel)]="v.titolo"
                    data-testid="modello-voce-titolo"
                  />
                </label>
                <label class="largo">
                  Descrizione
                  <input [name]="'descrizione' + i" maxlength="500" [(ngModel)]="v.descrizione" />
                </label>
                <label>
                  Riferimento
                  <input [name]="'riferimento' + i" maxlength="150" [(ngModel)]="v.riferimento" />
                </label>
                <label class="scelta">
                  <input type="checkbox" [name]="'obbligatoria' + i" [(ngModel)]="v.obbligatoria" /> Obbligatoria
                </label>
                @if (amministratore()) {
                  <ion-button size="small" fill="clear" color="danger" (click)="togli(i)">Togli</ion-button>
                }
              </div>
            }
          </fieldset>
          @if (amministratore()) {
            <ion-button fill="outline" (click)="aggiungi()" data-testid="modello-voce-aggiungi"
              >Aggiungi una voce</ion-button
            >
            <ion-button type="submit" [disabled]="inCorso()" data-testid="modello-salva">Salva il modello</ion-button>
            @if (id) {
              <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()">Elimina</ion-button>
            }
          }
          <ion-button fill="clear" (click)="form.set(null)">Chiudi</ion-button>
          <p>Le modifiche valgono per i fascicoli creati da ora in poi.</p>
        </form>
      }
    </ion-content>
  `,
  styles: `
    fieldset {
      border: 0;
      padding: 0;
      max-width: 900px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
      margin-bottom: 8px;
    }
    label.scelta {
      flex-direction: row;
    }
    .voce {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: flex-end;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .largo {
      flex: 1 1 300px;
    }
    .elenco {
      list-style: none;
      padding: 0;
    }
    .link {
      background: none;
      border: 0;
      padding: 0;
      color: var(--ion-color-primary);
      text-decoration: underline;
      cursor: pointer;
    }
  `,
})
export class ModelliFascicoloPage extends Scheda implements ViewWillEnter {
  private readonly api = inject(FascicoloService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly modelli = signal<ModelloElenco[]>([]);
  readonly form = signal<DatiModello | null>(null);
  readonly amministratore = (): boolean => this.azienda.amministratore();
  readonly data = dataIt;
  id: number | null = null;

  async ionViewWillEnter(): Promise<void> {
    await this.esegui(() => this.carica());
  }

  private async carica(): Promise<void> {
    this.modelli.set(await this.api.modelli(true));
  }

  nuovo(): void {
    this.id = null;
    this.form.set({ nome: '', descrizione: null, attivo: true, confermato: false, voci: [VOCE()] });
  }

  async apri(id: number): Promise<void> {
    await this.esegui(async () => {
      const m = await this.api.modello(id);
      this.id = m.id;
      this.form.set({
        nome: m.nome,
        descrizione: m.descrizione,
        attivo: m.attivo,
        confermato: m.confermatoIl !== null,
        voci: m.voci,
      });
    });
  }

  aggiungi(): void {
    this.form.update((f) => f && { ...f, voci: [...f.voci, VOCE()] });
  }

  togli(i: number): void {
    this.form.update((f) => f && { ...f, voci: f.voci.filter((_, n) => n !== i) });
  }

  async salva(): Promise<void> {
    const ok = await this.esegui(async () => {
      await this.api.salvaModello(this.form()!, this.id);
      await this.carica();
    });
    if (ok) {
      this.form.set(null);
      await this.avvisa('Modello salvato');
    }
  }

  async elimina(): Promise<void> {
    if (!(await this.conferma('Eliminare il modello?'))) return;
    const ok = await this.esegui(async () => {
      await this.api.eliminaModello(this.id!);
      await this.carica();
    });
    if (ok) this.form.set(null);
  }
}

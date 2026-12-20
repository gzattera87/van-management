import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonBadge, IonButton, IonInput, IonItem, IonLabel, IonList, IonText, IonToggle } from '@ionic/angular';

import { SoggettiService, type Contatto, type ContattoInput } from '../../core/soggetti.service';
import { Scheda } from '../../shared/scheda';

const vuoto = (): ContattoInput => ({ nome: '', ruolo: null, telefono: null, email: null, principale: false });

/** Persone di riferimento di un soggetto. */
@Component({
  selector: 'app-contatti-soggetto',
  imports: [FormsModule, IonList, IonItem, IonLabel, IonBadge, IonButton, IonInput, IonToggle, IonText],
  template: `
    <h2>Contatti</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    <ion-list>
      @for (c of contatti(); track c.id) {
        <ion-item data-testid="contatto">
          <ion-label class="ion-text-wrap">
            <h3>{{ c.nome }}{{ c.ruolo ? ' · ' + c.ruolo : '' }}</h3>
            <p>{{ recapiti(c) }}</p>
          </ion-label>
          @if (c.principale) {
            <ion-badge>Principale</ion-badge>
          }
          <ion-button fill="clear" (click)="modifica(c)">Modifica</ion-button>
          <ion-button fill="clear" color="danger" (click)="elimina(c)">Elimina</ion-button>
        </ion-item>
      }
    </ion-list>
    @if (form(); as f) {
      <form (ngSubmit)="salva(f)">
        <ion-list>
          <ion-item>
            <ion-input
              label="Nome"
              labelPlacement="floating"
              name="nome"
              maxlength="120"
              required
              [(ngModel)]="f.nome"
              data-testid="contatto-nome"
            />
          </ion-item>
          <ion-item>
            <ion-input label="Ruolo" labelPlacement="floating" name="ruolo" maxlength="60" [(ngModel)]="f.ruolo" />
          </ion-item>
          <ion-item>
            <ion-input label="Telefono" labelPlacement="floating" name="telefono" [(ngModel)]="f.telefono" />
          </ion-item>
          <ion-item>
            <ion-input label="Email" labelPlacement="floating" name="email" type="email" [(ngModel)]="f.email" />
          </ion-item>
          <ion-item>
            <ion-toggle name="principale" [(ngModel)]="f.principale">Contatto principale</ion-toggle>
          </ion-item>
        </ion-list>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="contatto-salva">Salva contatto</ion-button>
        <ion-button fill="clear" (click)="form.set(null)">Annulla</ion-button>
      </form>
    } @else {
      <ion-button fill="outline" (click)="nuovo()" data-testid="contatto-nuovo">Aggiungi contatto</ion-button>
    }
  `,
})
export class ContattiSoggettoComponent extends Scheda implements OnInit {
  private readonly api = inject(SoggettiService);

  readonly soggettoId = input.required<number>();
  readonly contatti = signal<Contatto[]>([]);
  readonly form = signal<ContattoInput | null>(null);
  private modificato?: number;

  async ngOnInit(): Promise<void> {
    await this.esegui(() => this.ricarica());
  }

  recapiti(c: Contatto): string {
    return [c.telefono, c.email].filter(Boolean).join(' · ');
  }
  nuovo(): void {
    this.modificato = undefined;
    this.form.set(vuoto());
  }
  modifica(c: Contatto): void {
    const { id, ...campi } = c;
    this.modificato = id;
    this.form.set(campi);
  }

  async salva(f: ContattoInput): Promise<void> {
    await this.esegui(async () => {
      await this.api.salvaContatto(this.soggettoId(), f, this.modificato);
      this.form.set(null);
      await this.ricarica();
    });
  }

  async elimina(c: Contatto): Promise<void> {
    if (!(await this.conferma(`Eliminare il contatto ${c.nome}?`))) return;
    await this.esegui(async () => {
      await this.api.eliminaContatto(this.soggettoId(), c.id);
      await this.ricarica();
    });
  }

  private async ricarica(): Promise<void> {
    this.contatti.set(await this.api.contatti(this.soggettoId()));
  }
}

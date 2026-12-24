import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonText } from '@ionic/angular';

import { CommesseService, type Foto } from '../../core/commesse.service';
import {
  ETICHETTA_ESITO,
  ETICHETTA_STATO_VOCE,
  FascicoloService,
  type Allegato,
  type DatiFascicolo,
  type EsitoCollaudo,
  type Fascicolo,
  type ModelloElenco,
  type NomeDipendente,
  type StatoVoce,
  type VoceFascicolo,
} from '../../core/fascicolo.service';
import { scaricaFile } from '../../core/file';
import { dataIt, numero } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

/** Fascicolo di collaudo della commessa: documenti da raccogliere, allegati ed esito. */
@Component({
  selector: 'app-commessa-fascicolo',
  imports: [FormsModule, RouterLink, IonButton, IonText],
  template: `
    <h2>Fascicolo di collaudo</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-fascicolo">{{ errore() }}</p></ion-text
      >
    }
    @if (fascicolo(); as f) {
      @if (f.daConfermare) {
        <ion-text color="warning"><p data-testid="da-confermare">Elenco da confermare con il tecnico</p></ion-text>
      }
      <p data-testid="avanzamento">
        {{ f.nomeModello }}: <strong>{{ f.presenti }} su {{ f.obbligatorie }}</strong> documenti obbligatori presenti.
      </p>
      @if (f.mancanti.length) {
        <p data-testid="mancanti">Mancano: {{ f.mancanti.join('; ') }}.</p>
      }
      <progress [value]="f.presenti" [max]="f.obbligatorie || 1" aria-label="Avanzamento del fascicolo"></progress>

      <ul class="voci">
        @for (v of f.voci; track v.id) {
          <li data-testid="voce-fascicolo">
            <div class="intestazione">
              <strong>{{ v.titolo }}</strong>
              <small>{{ v.obbligatoria ? 'obbligatoria' : 'facoltativa' }}</small>
              @if (v.riferimento) {
                <small>{{ v.riferimento }}</small>
              }
              @if (v.descrizione) {
                <small>{{ v.descrizione }}</small>
              }
            </div>
            <div class="campi">
              <label>
                Stato
                <select
                  [ngModel]="v.stato"
                  [disabled]="!modificabile() || inCorso()"
                  (ngModelChange)="salvaVoce(v, { stato: $event })"
                  data-testid="voce-stato"
                >
                  @for (s of stati; track s[0]) {
                    <option [ngValue]="s[0]">{{ s[1] }}</option>
                  }
                </select>
              </label>
              <label>
                Responsabile
                <select
                  [ngModel]="v.responsabileId"
                  [disabled]="!modificabile() || inCorso()"
                  (ngModelChange)="salvaVoce(v, { responsabileId: $event })"
                >
                  <option [ngValue]="null">Nessuno</option>
                  @if (v.responsabileId && !attivo(v.responsabileId)) {
                    <option [ngValue]="v.responsabileId">{{ v.responsabile }}</option>
                  }
                  @for (d of dipendenti(); track d.id) {
                    <option [ngValue]="d.id">{{ d.nome }} {{ d.cognome }}</option>
                  }
                </select>
              </label>
              <label>
                Entro il
                <input
                  type="date"
                  [value]="v.entroIl ?? ''"
                  [disabled]="!modificabile() || inCorso()"
                  (change)="salvaVoce(v, { entroIl: valore($event) })"
                />
              </label>
              <label class="note">
                Note
                <input
                  maxlength="500"
                  [value]="v.note ?? ''"
                  [disabled]="!modificabile() || inCorso()"
                  (change)="salvaVoce(v, { note: valore($event) })"
                />
              </label>
            </div>
            @if (v.allegati.length) {
              <ul class="allegati">
                @for (a of v.allegati; track a.id) {
                  <li data-testid="allegato">
                    <button type="button" class="link" (click)="apri(a)">{{ a.nomeFile }}</button>
                    @if (a.fotoId) {
                      <small>(foto della commessa)</small>
                    }
                    @if (modificabile()) {
                      <ion-button
                        size="small"
                        fill="clear"
                        color="danger"
                        [disabled]="inCorso()"
                        (click)="elimina(v, a)"
                        data-testid="allegato-elimina"
                        >Elimina</ion-button
                      >
                    }
                  </li>
                }
              </ul>
            }
            @if (modificabile()) {
              <div class="campi">
                <label>
                  Allega un file (PDF o immagine, fino a 10 MB)
                  <input
                    type="file"
                    accept="application/pdf,image/jpeg,image/png,image/webp"
                    [disabled]="inCorso()"
                    (change)="scelto(v, $event)"
                    data-testid="allegato-file"
                  />
                </label>
                @if (foto().length) {
                  <label>
                    Collega una foto
                    <select [disabled]="inCorso()" (change)="collega(v, $event)" data-testid="allegato-foto">
                      <option value="">Scegli…</option>
                      @for (x of foto(); track x.id) {
                        <option [value]="x.id">{{ x.didascalia ?? x.momento }} · {{ data(x.scattataIl) }}</option>
                      }
                    </select>
                  </label>
                }
              </div>
            }
          </li>
        }
      </ul>

      @if (modificabile()) {
        <form class="campi" (ngSubmit)="aggiungiVoce()">
          <label class="note">
            Nuova voce
            <input name="titolo" maxlength="150" [(ngModel)]="nuovoTitolo" data-testid="voce-nuova-titolo" />
          </label>
          <label class="scelta">
            <input type="checkbox" name="obbligatoria" [(ngModel)]="nuovaObbligatoria" /> Obbligatoria
          </label>
          <ion-button type="submit" fill="outline" [disabled]="inCorso()" data-testid="voce-aggiungi"
            >Aggiungi</ion-button
          >
        </form>
      }

      <h3>Collaudo</h3>
      <form class="campi" (ngSubmit)="salva()">
        <label>
          Data
          <input type="date" name="dataCollaudo" [(ngModel)]="dati.dataCollaudo" data-testid="collaudo-data" />
        </label>
        <label>
          Esito
          <select name="esito" [(ngModel)]="dati.esito" data-testid="collaudo-esito">
            <option [ngValue]="null">Non ancora</option>
            @for (e of esiti; track e[0]) {
              <option [ngValue]="e[0]">{{ e[1] }}</option>
            }
          </select>
        </label>
        <label>
          Protocollo
          <input name="protocollo" maxlength="60" [(ngModel)]="dati.protocollo" />
        </label>
        <label>
          Riserva di peso (kg), se diversa dalla proposta
          <input name="riserva" inputmode="numeric" [(ngModel)]="riserva" data-testid="collaudo-riserva" />
        </label>
        <label class="note">
          Note
          <textarea name="note" rows="2" maxlength="2000" [(ngModel)]="dati.note"></textarea>
        </label>
        <ion-button type="submit" [disabled]="inCorso() || !modificabile()" data-testid="collaudo-salva"
          >Salva il collaudo</ion-button
        >
      </form>
      <ion-button fill="outline" [disabled]="inCorso()" (click)="scaricaZip()" data-testid="fascicolo-zip"
        >Scarica tutti i documenti (zip)</ion-button
      >
    } @else if (caricato()) {
      <p data-testid="nessun-fascicolo">Nessun fascicolo.</p>
      @if (modificabile()) {
        <div class="campi">
          <label>
            Tipo di pratica
            <select [(ngModel)]="modelloId" data-testid="fascicolo-modello">
              @for (m of modelli(); track m.id) {
                <option [ngValue]="m.id">{{ m.nome }}</option>
              }
            </select>
          </label>
          <ion-button [disabled]="inCorso() || !modelloId" (click)="crea()" data-testid="fascicolo-crea"
            >Crea il fascicolo</ion-button
          >
        </div>
        <a routerLink="/gestione/modelli-fascicolo">Modelli di fascicolo</a>
      }
    }
  `,
  styles: `
    progress {
      width: 100%;
      max-width: 400px;
    }
    .voci {
      list-style: none;
      padding: 0;
    }
    .voci > li {
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      padding: 8px 0;
    }
    .intestazione {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: baseline;
    }
    .campi {
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
      align-items: flex-end;
      margin: 8px 0;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    label.note {
      flex: 1 1 260px;
    }
    label.scelta {
      flex-direction: row;
    }
    .allegati {
      padding-left: 16px;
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
export class CommessaFascicoloComponent extends Scheda {
  private readonly api = inject(FascicoloService);
  private readonly commesse = inject(CommesseService);

  readonly commessaId = input.required<number>();
  /** Falso per una commessa annullata. */
  readonly modificabile = input(true);
  /** Emesso dopo ogni modifica: il peso dipende dalla riserva. */
  readonly cambiato = output<void>();

  readonly fascicolo = signal<Fascicolo | null>(null);
  readonly caricato = signal(false);
  readonly modelli = signal<ModelloElenco[]>([]);
  readonly dipendenti = signal<NomeDipendente[]>([]);
  readonly foto = signal<Foto[]>([]);

  readonly stati = Object.entries(ETICHETTA_STATO_VOCE) as [StatoVoce, string][];
  readonly esiti = Object.entries(ETICHETTA_ESITO) as [EsitoCollaudo, string][];
  readonly data = dataIt;
  modelloId: number | null = null;
  nuovoTitolo = '';
  nuovaObbligatoria = true;
  riserva = '';
  dati: DatiFascicolo = { dataCollaudo: null, esito: null, protocollo: null, riservaKg: null, note: null, xmin: 0 };

  constructor() {
    super();
    effect(() => void this.carica(this.commessaId()));
  }

  /** Rilegge: nel frattempo possono essere arrivate foto o la conferma del modello. */
  ricarica(): Promise<void> {
    return this.carica(this.commessaId());
  }

  private async carica(id: number): Promise<void> {
    await this.esegui(async () => {
      const f = await this.api.fascicolo(id);
      if (f) {
        this.mostra(f);
        const [dipendenti, foto] = await Promise.all([this.api.dipendenti(), this.commesse.foto(id)]);
        this.dipendenti.set(dipendenti);
        this.foto.set(foto);
      } else {
        this.fascicolo.set(null);
        this.modelli.set(await this.api.modelli());
        this.modelloId ??= this.modelli()[0]?.id ?? null;
      }
      this.caricato.set(true);
    });
  }

  private mostra(f: Fascicolo): void {
    this.fascicolo.set(f);
    this.dati = {
      dataCollaudo: f.dataCollaudo,
      esito: f.esito,
      protocollo: f.protocollo,
      riservaKg: f.riservaKg,
      note: f.note,
      xmin: f.xmin,
    };
    this.riserva = f.riservaKg === null ? '' : String(f.riservaKg);
  }

  async crea(): Promise<void> {
    if (await this.esegui(async () => void (await this.api.crea(this.commessaId(), this.modelloId!)))) {
      await this.ricarica();
      this.cambiato.emit();
    }
  }

  async salva(): Promise<void> {
    const ok = await this.esegui(async () =>
      this.mostra(
        await this.api.salva(this.commessaId(), {
          ...this.dati,
          dataCollaudo: this.dati.dataCollaudo || null,
          riservaKg: numero(this.riserva),
        }),
      ),
    );
    if (ok) {
      this.cambiato.emit();
      await this.avvisa('Collaudo salvato');
    }
  }

  async salvaVoce(v: VoceFascicolo, modifica: Partial<VoceFascicolo>): Promise<void> {
    const x = { ...v, ...modifica };
    await this.modifica(() =>
      this.api.salvaVoce(this.commessaId(), v.id, {
        stato: x.stato,
        responsabileId: x.responsabileId,
        entroIl: x.entroIl || null,
        note: x.note || null,
      }),
    );
  }

  async aggiungiVoce(): Promise<void> {
    const titolo = this.nuovoTitolo.trim();
    if (!titolo) {
      this.errore.set('Indica il titolo della voce');
      return;
    }
    if (await this.modifica(() => this.api.aggiungiVoce(this.commessaId(), titolo, this.nuovaObbligatoria))) {
      this.nuovoTitolo = '';
    }
  }

  async scelto(v: VoceFascicolo, e: Event): Promise<void> {
    const campo = e.target as HTMLInputElement;
    const file = campo.files?.[0];
    campo.value = '';
    if (file) await this.modifica(() => this.api.allega(this.commessaId(), v.id, { file }));
  }

  async collega(v: VoceFascicolo, e: Event): Promise<void> {
    const campo = e.target as HTMLSelectElement;
    const fotoId = Number(campo.value);
    campo.value = '';
    if (fotoId) await this.modifica(() => this.api.allega(this.commessaId(), v.id, { fotoId }));
  }

  async elimina(v: VoceFascicolo, a: Allegato): Promise<void> {
    if (!(await this.conferma(`Eliminare ${a.nomeFile}?`))) return;
    await this.modifica(() => this.api.eliminaAllegato(this.commessaId(), v.id, a.id));
  }

  async apri(a: Allegato): Promise<void> {
    if (/^https?:/i.test(a.url)) {
      window.open(a.url, '_blank');
      return;
    }
    await this.esegui(async () => scaricaFile(await this.api.file(a.url, a.nomeFile)));
  }

  async scaricaZip(): Promise<void> {
    await this.esegui(async () => scaricaFile(await this.api.zip(this.commessaId())));
  }

  attivo(id: number): boolean {
    return this.dipendenti().some((d) => d.id === id);
  }

  valore(e: Event): string {
    return (e.target as HTMLInputElement).value;
  }

  private modifica(azione: () => Promise<Fascicolo>): Promise<boolean> {
    return this.esegui(async () => {
      const f = await azione();
      // I campi del collaudo non salvati restano; cambia solo ciò che viene dal server.
      this.fascicolo.set(f);
      this.dati.xmin = f.xmin;
    });
  }
}

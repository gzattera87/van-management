import { Component, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonContent, IonItem, IonLabel, IonList, IonNote, IonText, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { ETICHETTA_ESITO, FascicoloService, type FascicoloIncompleto } from '../../core/fascicolo.service';
import { FattureService, type DaCaricare } from '../../core/fatture.service';
import { dataIt, euro } from '../../core/formati';
import { SoggettiService, type DaRicontattare } from '../../core/soggetti.service';

import { CruscottoComponent } from './cruscotto.component';

/** Pagina iniziale dell'area Gestione. */
@Component({
  selector: 'app-inizio',
  imports: [IonContent, IonList, IonItem, IonLabel, IonNote, IonText, RouterLink, CruscottoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Inizio</h1>
      <app-cruscotto />
      <section data-testid="da-ricontattare">
        <h2>Da ricontattare</h2>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert">{{ errore() }}</p></ion-text
          >
        }
        @if (elenco(); as righe) {
          @if (!righe.length) {
            <p>Nessuno da ricontattare oggi.</p>
          }
          <ion-list>
            @for (x of righe; track x.id) {
              <ion-item button [routerLink]="['/gestione/soggetti', x.id]" data-testid="da-ricontattare-riga">
                <ion-label class="ion-text-wrap">
                  <h3>{{ x.nomeCompleto }}</h3>
                  <p>{{ recapiti(x) }}</p>
                  @if (x.ultimaNota) {
                    <p>{{ x.ultimaNota }}</p>
                  }
                </ion-label>
                <ion-note slot="end" [color]="x.giorniRitardo ? 'danger' : undefined">{{ ritardo(x) }}</ion-note>
              </ion-item>
            }
          </ion-list>
        }
      </section>
      <section data-testid="fascicoli-incompleti">
        <h2>Fascicoli incompleti</h2>
        @if (fascicoli(); as righe) {
          @if (!righe.length) {
            <p>Nessun fascicolo incompleto.</p>
          }
          <ion-list>
            @for (x of righe; track x.commessaId) {
              <ion-item button [routerLink]="['/gestione/commesse', x.commessaId]" data-testid="fascicolo-incompleto">
                <ion-label class="ion-text-wrap">
                  <h3>{{ x.numero }}/{{ x.anno }} · {{ x.cliente }}</h3>
                  <p>{{ x.titolo }}{{ x.consegnaPrevista ? ' · consegna ' + dataIt(x.consegnaPrevista) : '' }}</p>
                  @if (x.mancanti.length) {
                    <p>Mancano: {{ x.mancanti.join('; ') }}</p>
                  }
                </ion-label>
                <ion-note slot="end" [color]="x.esito ? 'danger' : undefined">{{
                  x.esito ? esiti[x.esito] : x.presenti + ' su ' + x.obbligatorie
                }}</ion-note>
              </ion-item>
            }
          </ion-list>
        }
      </section>
      <section data-testid="da-caricare">
        <h2>Da caricare sul portale</h2>
        @if (daCaricare(); as righe) {
          @if (!righe.length) {
            <p>Nessuna fattura in attesa.</p>
          }
          <ion-list>
            @for (x of righe; track x.id) {
              <ion-item button [routerLink]="['/gestione/fatture', x.id]" data-testid="da-caricare-riga">
                <ion-label class="ion-text-wrap">
                  <h3>{{ x.numeroStampato }} · {{ x.cliente }}</h3>
                  <p>{{ dataIt(x.data) }} · {{ euro(x.totale) }}</p>
                </ion-label>
                <ion-note slot="end" [color]="x.inRitardo ? 'danger' : undefined">{{ attesa(x) }}</ion-note>
              </ion-item>
            }
          </ion-list>
        }
      </section>
    </ion-content>
  `,
})
export class InizioPage implements ViewWillEnter {
  private readonly cruscotto = viewChild(CruscottoComponent);
  private readonly api = inject(SoggettiService);
  private readonly fatture = inject(FattureService);
  private readonly apiFascicoli = inject(FascicoloService);
  readonly fascicoli = signal<FascicoloIncompleto[] | null>(null);
  readonly esiti = ETICHETTA_ESITO;
  readonly daCaricare = signal<DaCaricare[] | null>(null);
  readonly dataIt = dataIt;
  readonly euro = euro;
  readonly elenco = signal<DaRicontattare[] | null>(null);
  readonly errore = signal('');

  async ionViewWillEnter(): Promise<void> {
    void this.cruscotto()?.carica();
    this.errore.set('');
    try {
      this.elenco.set(await this.api.daRicontattare());
      this.daCaricare.set(await this.fatture.daCaricare());
      this.fascicoli.set(await this.apiFascicoli.incompleti());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  attesa(x: DaCaricare): string {
    return x.giorni === 1 ? 'da 1 giorno' : `da ${x.giorni} giorni`;
  }
  recapiti(x: DaRicontattare): string {
    return [x.telefono, x.email].filter(Boolean).join(' · ');
  }
  ritardo(x: DaRicontattare): string {
    const g = x.giorniRitardo;
    return g === 0 ? 'oggi' : `${dataIt(x.prossimoContatto)} · ${g === 1 ? '1 giorno' : `${g} giorni`} di ritardo`;
  }
}

import { Injectable, type Type, inject } from '@angular/core';
import { ModalController, ToastController } from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { ConnessioneService } from '../../core/connessione.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Attrezzatura, Cliente, IndirizzoCliente, Mezzo, TipoAttivita, UnitaMisura } from '../../core/modelli';

/** Le anagrafiche che si possono creare da un campo di scelta, con la voce che la loro modale restituisce. */
export interface VociCreate {
  cliente: Cliente;
  indirizzo: IndirizzoCliente;
  attivita: TipoAttivita;
  attrezzatura: Attrezzatura;
  mezzo: Mezzo;
  'unita-misura': UnitaMisura;
}
export type TipoVoce = keyof VociCreate;

/** Import dinamico: le modali di anagrafica usano a loro volta il lookup, uno statico creerebbe un ciclo. */
const MODALI: Record<TipoVoce, () => Promise<Type<unknown>>> = {
  cliente: async () => (await import('../../pagine/anagrafiche/modali-clienti')).ModaleCliente,
  indirizzo: async () => (await import('../../pagine/anagrafiche/modali-clienti')).ModaleIndirizzo,
  attivita: async () => (await import('../../pagine/anagrafiche/modali')).ModaleAttivita,
  attrezzatura: async () => (await import('../../pagine/anagrafiche/modali')).ModaleAttrezzatura,
  mezzo: async () => (await import('../../pagine/anagrafiche/modali')).ModaleMezzo,
  'unita-misura': async () => (await import('../../pagine/anagrafiche/modali')).ModaleUnitaMisura,
};

/**
 * Crea una voce di anagrafica senza lasciare il modulo in corso: apre sopra di esso la modale di Anagrafiche e, salvata,
 * aggiorna le copie locali di cataloghi e clienti.
 */
@Injectable({ providedIn: 'root' })
export class CreazioneInLineaService {
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);
  private readonly connessione = inject(ConnessioneService);
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly cataloghi = inject(CataloghiService);
  private readonly clienti = inject(ClientiService);
  /** Un doppio tocco non deve aprire due modali; aperta la prima, se ne può impilare un'altra. */
  private inApertura = false;

  /** @param props componentProps della modale (es. `clienteId` per l'indirizzo). `null` se non si è creato nulla. */
  async crea<K extends TipoVoce>(tipo: K, props: Record<string, unknown> = {}): Promise<VociCreate[K] | null> {
    if (!this.connessione.online()) {
      await this.avvisa('Serve la connessione');
      return null;
    }
    if (this.inApertura) return null;
    this.inApertura = true;
    let modale: HTMLIonModalElement;
    try {
      const component = await MODALI[tipo]();
      const componentProps = tipo === 'attrezzatura' ? { elencoUnita: await this.anagrafiche.unitaMisura(), ...props } : props;
      modale = await this.modali.create({ component, componentProps });
      await modale.present();
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e));
      return null;
    } finally {
      this.inApertura = false;
    }
    const { data, role } = await modale.onWillDismiss<VociCreate[K]>();
    if (role !== 'salvato' || !data) return null;
    await this.aggiorna(tipo, data, props);
    return data;
  }

  /** Le unità di misura non hanno una copia locale: le aggiorna chi le ha chieste. */
  private async aggiorna(tipo: TipoVoce, voce: VociCreate[TipoVoce], props: Record<string, unknown>): Promise<void> {
    switch (tipo) {
      case 'cliente': return this.clienti.aggiungiCliente(voce as Cliente);
      case 'indirizzo': return this.clienti.aggiungiIndirizzo(props['clienteId'] as number, voce as IndirizzoCliente);
      case 'attivita': return this.cataloghi.aggiungiAttivita(voce as TipoAttivita);
      case 'attrezzatura': return this.cataloghi.aggiungiAttrezzatura(voce as Attrezzatura);
      case 'mezzo': return this.cataloghi.aggiungiMezzo(voce as Mezzo);
    }
  }

  private async avvisa(message: string) {
    const t = await this.toast.create({ message, duration: 3000, color: 'medium', position: 'top' });
    await t.present();
  }
}

import { Directive, inject, signal } from '@angular/core';
import { AlertController, ToastController } from '@ionic/angular';

import { messaggioErroreApi } from '../core/errori';

/** Parte comune delle schede dell'area Gestione: errore, attesa, avvisi e conferma delle eliminazioni. */
@Directive()
export abstract class Scheda {
  protected readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly errore = signal('');
  readonly inCorso = signal(false);

  /** Esegue l'azione mostrando l'eventuale errore; false se è fallita. */
  protected async esegui(azione: () => Promise<void>): Promise<boolean> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
      return true;
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
      return false;
    } finally {
      this.inCorso.set(false);
    }
  }

  protected async avvisa(message: string): Promise<void> {
    await (await this.toast.create({ message, duration: 2000, position: 'top' })).present();
  }

  protected async conferma(header: string, azione = 'Elimina'): Promise<boolean> {
    const a = await this.alert.create({
      header,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: azione, role: 'destructive', htmlAttributes: { 'data-testid': 'conferma' } },
      ],
    });
    await a.present();
    return (await a.onDidDismiss()).role === 'destructive';
  }
}

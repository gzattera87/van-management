import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AlertController } from '@ionic/angular';

import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { CodaService } from './coda.service';
import { DbLocaleService } from './db-locale.service';
import { NotificheService } from './notifiche.service';
import { SbloccoService } from './sblocco.service';
import { SessioneService } from './sessione.service';
import { SincronizzazioneService } from './sincronizzazione.service';

/** Uscita dall'account, dal menu e dalla schermata di blocco. */
@Injectable({ providedIn: 'root' })
export class UscitaService {
  private readonly auth = inject(AuthService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly sblocco = inject(SbloccoService);
  private readonly sessione = inject(SessioneService);
  private readonly router = inject(Router);
  private readonly coda = inject(CodaService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly sincronizzazione = inject(SincronizzazioneService);
  private readonly alert = inject(AlertController);
  private readonly notifiche = inject(NotificheService);

  /** Esce dall'account; con registrazioni non ancora inviate chiede conferma (andrebbero perse). Falso se annullata. */
  async esegui(): Promise<boolean> {
    const inCoda = await this.coda.contaTutti();
    if (inCoda > 0 && !(await this.confermaPerdita(inCoda))) return false;
    // Prima di uscire: serve ancora il token di accesso.
    await this.notifiche.rimuoviDispositivo();
    await this.auth.esci();
    this.sincronizzazione.ferma();
    this.coda.svuota();
    await this.dbLocale.eliminaTutto((this.sessione.me()?.aziende ?? []).map((a) => a.id));
    this.sessione.svuota();
    await this.azienda.imposta(null);
    await this.router.navigateByUrl('/login', { replaceUrl: true });
    // Modali e avvisi aperti sopravvivono al cambio di pagina: con i loro dati non devono restare sopra il login.
    await this.chiudiSovrapposizioni();
    // Per ultimo: finché si vede ancora qualcosa dell'account, l'app resta bloccata.
    this.sblocco.rimuovi();
    return true;
  }

  private async confermaPerdita(n: number): Promise<boolean> {
    const alert = await this.alert.create({
      header: 'Registrazioni non inviate',
      message:
        n === 1
          ? 'C’è 1 registrazione non ancora inviata: uscendo andrà persa.'
          : `Ci sono ${n} registrazioni non ancora inviate: uscendo andranno perse.`,
      buttons: [
        { text: 'Resta', role: 'cancel', htmlAttributes: { 'data-testid': 'uscita-resta' } },
        { text: 'Esci comunque', role: 'confirm', htmlAttributes: { 'data-testid': 'uscita-conferma' } },
      ],
    });
    await alert.present();
    return (await alert.onDidDismiss()).role === 'confirm';
  }

  private async chiudiSovrapposizioni(): Promise<void> {
    const aperte = document.querySelectorAll<HTMLElement & { dismiss?: () => Promise<boolean> }>(
      'ion-modal, ion-alert, ion-action-sheet, ion-popover',
    );
    await Promise.all(Array.from(aperte, (o) => o.dismiss?.().catch(() => false)));
  }
}

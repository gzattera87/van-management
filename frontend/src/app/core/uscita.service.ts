import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';

import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { CataloghiService } from './cataloghi.service';
import { ClientiService } from './clienti.service';
import { CodaService } from './coda.service';
import { DbLocaleService } from './db-locale.service';
import { NotificheService } from './notifiche.service';
import { SbloccoService } from './sblocco.service';
import { SessioneService } from './sessione.service';
import { SincronizzazioneService } from './sincronizzazione.service';

/** Avviso da confermare prima di uscire con interventi non inviati. */
export const avvisoNonInviati = (n: number): string =>
  n === 1 ? '1 intervento non ancora inviato andrà perso' : `${n} interventi non ancora inviati andranno persi`;

/** Uscita dall'account, dal menu e dalla schermata di blocco. La conferma la chiede chi chiama. */
@Injectable({ providedIn: 'root' })
export class UscitaService {
  private readonly auth = inject(AuthService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly cataloghi = inject(CataloghiService);
  private readonly clienti = inject(ClientiService);
  private readonly coda = inject(CodaService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly notifiche = inject(NotificheService);
  private readonly sblocco = inject(SbloccoService);
  private readonly sessione = inject(SessioneService);
  private readonly sincronizzazione = inject(SincronizzazioneService);
  private readonly router = inject(Router);

  /** Interventi in coda in tutte le aziende: uscendo vanno persi. */
  contaNonInviati(): Promise<number> {
    return this.coda.contaTutti();
  }

  async esegui(): Promise<void> {
    const aziende = this.azienda.aziende().map((x) => x.id);
    this.sincronizzazione.ferma();
    this.coda.svuota();
    // Prima di uscire (serve ancora il token di accesso): il dispositivo non riceve più le notifiche di questo account.
    await this.notifiche.rimuoviDispositivo();
    await this.auth.esci();
    this.sessione.svuota();
    this.cataloghi.svuota();
    this.clienti.svuota();
    // Cache e code di tutte le aziende: non devono passare a un altro account sullo stesso dispositivo.
    await this.dbLocale.eliminaTutto(aziende);
    await this.azienda.imposta(null);
    await this.router.navigateByUrl('/login', { replaceUrl: true });
    // Modali e avvisi aperti sopravvivono al cambio di pagina: con i loro dati non devono restare sopra il login.
    await this.chiudiSovrapposizioni();
    // Per ultimo: finché si vede ancora qualcosa dell'account, l'app resta bloccata.
    this.sblocco.rimuovi();
  }

  private async chiudiSovrapposizioni(): Promise<void> {
    const aperte = document.querySelectorAll<HTMLElement & { dismiss?: () => Promise<boolean> }>(
      'ion-modal, ion-alert, ion-action-sheet, ion-popover',
    );
    await Promise.all(Array.from(aperte, (o) => o.dismiss?.().catch(() => false)));
  }
}

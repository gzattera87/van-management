import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';

import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { SbloccoService } from './sblocco.service';
import { SessioneService } from './sessione.service';

/** Uscita dall'account, dal menu e dalla schermata di blocco. */
@Injectable({ providedIn: 'root' })
export class UscitaService {
  private readonly auth = inject(AuthService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly sblocco = inject(SbloccoService);
  private readonly sessione = inject(SessioneService);
  private readonly router = inject(Router);

  async esegui(): Promise<void> {
    await this.auth.esci();
    this.sessione.svuota();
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

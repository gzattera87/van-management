import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { SessioneService } from './sessione.service';

/** Richiede la sessione; carica `/me` una volta e sceglie l'azienda corrente. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const sessione = inject(SessioneService);
  const azienda = inject(AziendaCorrenteService);
  const router = inject(Router);

  await auth.pronto;
  if (!auth.autenticato) return router.parseUrl('/login');

  if (!sessione.me()) {
    try {
      await azienda.inizializza(await sessione.carica());
    } catch {
      await auth.esci();
      return router.parseUrl('/login');
    }
  }
  const me = sessione.me()!;
  if (me.aziende.length === 0 && !me.gestorePiattaforma) return router.parseUrl('/non-abilitato');
  return true;
};

/** Pagine di accesso: se la sessione c'è già si va direttamente all'app. */
export const soloOspiteGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  await auth.pronto;
  return auth.autenticato ? inject(Router).parseUrl('/') : true;
};

/** Un Operatore che apre a mano una pagina amministrativa torna a "Oggi". */
export const soloAmministratore: CanActivateFn = () =>
  inject(AziendaCorrenteService).amministratore() || inject(Router).parseUrl('/oggi');

export const soloGestore: CanActivateFn = () =>
  inject(SessioneService).gestore() || inject(Router).parseUrl('/oggi');

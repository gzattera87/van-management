import { inject } from '@angular/core';
import { CanActivateChildFn, CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { prendiInvitoInSospeso } from './invito-in-sospeso';
import { SessioneService } from './sessione.service';

/** Richiede la sessione; carica `/me` una volta e sceglie l'azienda corrente. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const sessione = inject(SessioneService);
  const azienda = inject(AziendaCorrenteService);
  const router = inject(Router);

  await auth.pronto;
  if (!auth.autenticato) return router.parseUrl('/login');

  // Rientro dal login o dalla registrazione dopo aver aperto un link di invito: prima di "non abilitato".
  const invito = await prendiInvitoInSospeso();
  if (invito) return router.parseUrl('/invito/' + encodeURIComponent(invito));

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

/**
 * Link delle notifiche (`/oggi/nuovo?azienda=3`): prima di aprire la pagina si passa all'azienda indicata, se è tra
 * quelle dell'utente, poi si prosegue sullo stesso indirizzo senza il parametro.
 */
export const aziendaDaLink: CanActivateChildFn = async (_route, state) => {
  const router = inject(Router);
  const azienda = inject(AziendaCorrenteService);
  const url = router.parseUrl(state.url);
  const id = Number(url.queryParams['azienda']);
  if (!('azienda' in url.queryParams)) return true;
  delete url.queryParams['azienda'];
  if (azienda.aziende().some((a) => a.id === id) && id !== azienda.aziendaId()) await azienda.imposta(id);
  return url;
};

/** Pagine di accesso: se la sessione c'è già si va direttamente all'app. */
export const soloOspiteGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  await auth.pronto;
  return auth.autenticato ? inject(Router).parseUrl('/') : true;
};

const versoSchedaIniziale = () => inject(Router).parseUrl('/' + inject(AziendaCorrenteService).tabIniziale());

/** Apre la scheda di partenza del ruolo nell'azienda corrente (Oggi, oppure Mese per chi non registra ore). */
export const schedaIniziale: CanActivateFn = () => versoSchedaIniziale();

/** Un Operatore che apre a mano una pagina amministrativa torna alla sua scheda iniziale ("Oggi"). */
export const soloAmministratore: CanActivateFn = () =>
  inject(AziendaCorrenteService).amministratore() || versoSchedaIniziale();

export const soloGestore: CanActivateFn = () =>
  inject(SessioneService).gestore() || versoSchedaIniziale();

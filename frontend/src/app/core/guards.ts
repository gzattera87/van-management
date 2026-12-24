import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ANAGRAFICHE, anagraficaValida } from './importazioni.service';
import { prendiInvitoInSospeso } from './invito-in-sospeso';
import { SessioneService } from './sessione.service';

/** Richiede la sessione; carica `/me` una volta e sceglie l'azienda corrente. */
export const authGuard: CanActivateFn = async (route) => {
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
  // Link di una notifica: si apre nell'azienda che l'ha mandata.
  const richiesta = Number(route.queryParamMap.get('azienda'));
  if (me.aziende.some((a) => a.id === richiesta) && richiesta !== azienda.aziendaId()) await azienda.imposta(richiesta);
  if (me.aziende.length === 0 && !me.gestorePiattaforma) return router.parseUrl('/non-abilitato');
  return true;
};

/** Pagine di accesso: se la sessione c'è già si va direttamente all'app. */
export const soloOspiteGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  await auth.pronto;
  return auth.autenticato ? inject(Router).parseUrl('/') : true;
};

const versoPaginaIniziale = () => inject(Router).parseUrl(inject(AziendaCorrenteService).paginaIniziale());

/** Apre la pagina di partenza del ruolo nell'azienda corrente. */
export const paginaIniziale: CanActivateFn = () => versoPaginaIniziale();

// Chi apre a mano una pagina non permessa dal ruolo torna alla propria pagina iniziale.
export const soloAmministratore: CanActivateFn = () =>
  inject(AziendaCorrenteService).amministratore() || versoPaginaIniziale();

export const soloGestione: CanActivateFn = () => inject(AziendaCorrenteService).gestione() || versoPaginaIniziale();

export const soloOfficina: CanActivateFn = () => inject(AziendaCorrenteService).officina() || versoPaginaIniziale();

export const soloGestore: CanActivateFn = () => inject(SessioneService).gestore() || versoPaginaIniziale();

/** Le anagrafiche che crea solo l'Amministratore le importa solo lui; il resto anche l'Ufficio. */
export const importazionePermessa: CanActivateFn = (route) => {
  const azienda = inject(AziendaCorrenteService);
  const anagrafica = route.paramMap.get('anagrafica');
  const soloAmministratore = anagraficaValida(anagrafica) && !!ANAGRAFICHE[anagrafica].soloAmministratore;
  const permessa = soloAmministratore ? azienda.amministratore() : azienda.gestione();
  return permessa || versoPaginaIniziale();
};

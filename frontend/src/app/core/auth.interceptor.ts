import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, tap, throwError } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ConnessioneService } from './connessione.service';
import { IGNORA_404 } from './errori';
import { SessioneService } from './sessione.service';

/**
 * Aggiunge il Bearer alle chiamate all'API; un 404 su rotte di azienda ricarica i permessi. L'esito di ogni chiamata
 * aggiorna lo stato della connessione (risposta del server = online, errore di rete = offline).
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiBase)) return next(req);

  const auth = inject(AuthService);
  const sessione = inject(SessioneService);
  const azienda = inject(AziendaCorrenteService);
  const connessione = inject(ConnessioneService);
  const router = inject(Router);

  // Senza rete Firebase può non riuscire a rinnovare il token: per chi chiama è un errore di rete (status 0).
  const token = auth.token().catch(() => {
    throw new HttpErrorResponse({ status: 0, statusText: 'Rinnovo della sessione non riuscito', url: req.url });
  });

  return from(token).pipe(
    switchMap((t) => next(t ? req.clone({ setHeaders: { Authorization: `Bearer ${t}` } }) : req)),
    tap({ complete: () => connessione.segnalaRisposta() }),
    catchError((err: HttpErrorResponse) => {
      if (err instanceof HttpErrorResponse && err.status === 0) connessione.segnalaErroreRete();
      else connessione.segnalaRisposta();
      if (err.status === 404 && req.url.includes('/api/v1/aziende/') && !req.context.get(IGNORA_404)) {
        // Permessi cambiati (dipendente o azienda disattivati): si rilegge /me.
        sessione.carica()
          .then(async (me) => {
            await azienda.inizializza(me);
            await router.navigateByUrl(me.aziende.length || me.gestorePiattaforma ? '/' : '/non-abilitato', { replaceUrl: true });
          })
          .catch(() => undefined);
      }
      return throwError(() => err);
    }),
  );
};

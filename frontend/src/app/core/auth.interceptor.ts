import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { SessioneService } from './sessione.service';

/** Aggiunge il Bearer alle chiamate all'API; un 404 su rotte di azienda ricarica i permessi. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiBase)) return next(req);

  const auth = inject(AuthService);
  const sessione = inject(SessioneService);
  const azienda = inject(AziendaCorrenteService);
  const router = inject(Router);

  return from(auth.token()).pipe(
    switchMap((token) =>
      next(token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req)),
    catchError((err: HttpErrorResponse) => {
      if (err.status === 404 && req.url.includes('/api/v1/aziende/')) {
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

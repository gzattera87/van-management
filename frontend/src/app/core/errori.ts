import { HttpContextToken, HttpErrorResponse } from '@angular/common/http';

/** Richieste il cui 404 è un esito normale: l'interceptor non ricarica i permessi. */
export const IGNORA_404 = new HttpContextToken<boolean>(() => false);

/** Messaggio leggibile da un errore dell'API (ProblemDetails, con eventuali errori per campo). */
export function messaggioErroreApi(e: unknown): string {
  if (!(e instanceof HttpErrorResponse)) return 'Operazione non riuscita, riprova';
  if (e.status === 0) return 'Connessione assente';
  const p = e.error as { title?: string; errors?: Record<string, string[]> } | null;
  const campi = p?.errors ? Object.values(p.errors).flat() : [];
  if (campi.length) return campi.join(' · ');
  if (e.status === 409 && p?.title) return p.title;
  return p?.title ?? 'Operazione non riuscita, riprova';
}

/** La richiesta non ha raggiunto il server (rete assente, timeout, sessione non rinnovabile offline). */
export function erroreDiRete(e: unknown): boolean {
  return e instanceof HttpErrorResponse && e.status === 0;
}

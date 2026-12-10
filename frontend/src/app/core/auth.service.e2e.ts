import { Injectable, signal } from '@angular/core';

export type EsitoLogin = 'ok' | 'annullato' | 'email-non-verificata';
export function messaggioErroreAuth(_e: unknown): string { return 'Operazione non riuscita, riprova'; }

const UTENTE = { uid: 'e2e', email: 'e2e@test.it', displayName: 'Utente e2e' };

/**
 * Sostituto di AuthService per i test e2e (configurazione "e2e", vedi angular.json):
 * nessun Firebase; la sessione è la chiave `e2e-utente` di localStorage.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  readonly utente = signal<typeof UTENTE | null>(localStorage.getItem('e2e-utente') ? UTENTE : null);
  readonly pronto = Promise.resolve();

  get autenticato(): boolean { return this.utente() !== null; }
  async token(): Promise<string | null> { return this.autenticato ? 'token-e2e' : null; }
  async loginGoogle(): Promise<EsitoLogin> { return this.entra(); }
  async loginEmail(_email: string, _password: string): Promise<EsitoLogin> { return this.entra(); }
  async registra(_email: string, _password: string): Promise<void> {}
  async reimpostaPassword(_email: string): Promise<void> {}
  async esci(): Promise<void> { localStorage.removeItem('e2e-utente'); this.utente.set(null); }

  private entra(): EsitoLogin {
    localStorage.setItem('e2e-utente', '1');
    this.utente.set(UTENTE);
    return 'ok';
  }
}

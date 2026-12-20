import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';

import { AuthService } from './auth.service';

export const CHIAVE_SBLOCCO = 'sblocco-biometrico';
/** Tempo in background oltre il quale l'app si blocca di nuovo. */
export const BLOCCO_DOPO_MS = 5 * 60_000;
const TIMEOUT_MS = 60_000;
/** Bit "user verified" nei flag di `authenticatorData` (byte 32). */
const FLAG_UV = 0x04;

/** Preferenza del dispositivo: account che ha attivato lo sblocco e credenziale WebAuthn (base64url). */
interface Impostazione {
  uid: string;
  credentialId: string;
}

const casuali = (n: number) => crypto.getRandomValues(new Uint8Array(n));

const inBase64Url = (b: ArrayBuffer) =>
  btoa(String.fromCharCode(...new Uint8Array(b)))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '');

const daBase64Url = (s: string) =>
  Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/')), (c) => c.charCodeAt(0));

function leggi(): Impostazione | null {
  try {
    const v = JSON.parse(localStorage.getItem(CHIAVE_SBLOCCO) ?? 'null') as Partial<Impostazione> | null;
    return typeof v?.uid === 'string' && typeof v.credentialId === 'string' ? (v as Impostazione) : null;
  } catch {
    return null;
  }
}

/**
 * Blocco locale dell'app sopra la sessione Firebase, sbloccato con l'autenticatore del dispositivo (WebAuthn).
 * La firma non viene verificata: non c'è un server di mezzo, così lo sblocco funziona anche senza rete.
 * Protegge da chi prende in mano un telefono sbloccato, non da chi controlla il browser.
 */
@Injectable({ providedIn: 'root' })
export class SbloccoService {
  private readonly auth = inject(AuthService);
  private readonly impostazione = signal(leggi());
  private nascostaDalle: number | null = null;
  private inCorso = false;

  /** Il dispositivo ha un autenticatore integrato con verifica dell'utente. */
  readonly disponibile = signal(false);
  /** Lo sblocco è attivo su questo dispositivo per l'account corrente. */
  readonly attivo = computed(() => {
    const uid = this.auth.utente()?.uid;
    return uid !== undefined && this.impostazione()?.uid === uid;
  });
  /** Bloccata subito se c'è l'impostazione, prima ancora di sapere chi è l'utente: nessun lampo di contenuti. */
  readonly bloccato = signal(this.impostazione() !== null);
  /** L'ultimo tentativo chiesto dall'utente è fallito. */
  readonly errore = signal(false);

  constructor() {
    void this.verificaDisponibilita();
    void this.auth.pronto.then(() => {
      if (!this.auth.utente()) this.rimuovi();
      else if (!this.attivo()) this.bloccato.set(false);
    });
    const cambioVisibilita = () => this.cambioVisibilita();
    document.addEventListener('visibilitychange', cambioVisibilita);
    inject(DestroyRef).onDestroy(() => document.removeEventListener('visibilitychange', cambioVisibilita));
  }

  /** Registra la credenziale sul dispositivo. False se l'utente annulla o la registrazione fallisce. */
  async attiva(): Promise<boolean> {
    const utente = this.auth.utente();
    if (!utente) return false;
    const nome = utente.email ?? 'Allestimenti';
    try {
      const credenziale = (await navigator.credentials.create({
        publicKey: {
          rp: { name: 'Allestimenti' },
          user: { id: casuali(16), name: nome, displayName: utente.displayName ?? nome },
          challenge: casuali(32),
          pubKeyCredParams: [
            { type: 'public-key', alg: -7 },
            { type: 'public-key', alg: -257 },
          ],
          authenticatorSelection: {
            authenticatorAttachment: 'platform',
            userVerification: 'required',
            residentKey: 'discouraged',
          },
          attestation: 'none',
          timeout: TIMEOUT_MS,
        },
      })) as PublicKeyCredential | null;
      if (!credenziale) return false;
      const impostazione = { uid: utente.uid, credentialId: inBase64Url(credenziale.rawId) };
      localStorage.setItem(CHIAVE_SBLOCCO, JSON.stringify(impostazione));
      this.impostazione.set(impostazione);
      return true;
    } catch {
      return false;
    }
  }

  disattiva(): void {
    this.rimuovi();
  }

  /** Toglie l'impostazione dal dispositivo (disattivazione e uscita). */
  rimuovi(): void {
    localStorage.removeItem(CHIAVE_SBLOCCO);
    this.impostazione.set(null);
    this.errore.set(false);
    this.bloccato.set(false);
  }

  /**
   * Chiede la conferma biometrica, una richiesta alla volta. `manuale` = l'ha chiesta l'utente: solo allora il
   * fallimento si segnala (Safari può rifiutare la richiesta automatica senza un tocco).
   */
  async sblocca(manuale: boolean): Promise<boolean> {
    const impostazione = this.impostazione();
    if (!impostazione || this.inCorso) return false;
    this.inCorso = true;
    this.errore.set(false);
    try {
      const credenziale = (await navigator.credentials.get({
        publicKey: {
          challenge: casuali(32),
          allowCredentials: [{ type: 'public-key', id: daBase64Url(impostazione.credentialId) }],
          userVerification: 'required',
          timeout: TIMEOUT_MS,
        },
      })) as PublicKeyCredential | null;
      if (!credenziale || inBase64Url(credenziale.rawId) !== impostazione.credentialId) throw new Error('Credenziale');
      const dati = (credenziale.response as AuthenticatorAssertionResponse).authenticatorData;
      if (!(new Uint8Array(dati)[32] & FLAG_UV)) throw new Error('Utente non verificato');
      this.bloccato.set(false);
      return true;
    } catch {
      this.errore.set(manuale);
      return false;
    } finally {
      this.inCorso = false;
    }
  }

  private async verificaDisponibilita(): Promise<void> {
    try {
      this.disponibile.set(
        window.isSecureContext && (await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable()),
      );
    } catch {
      this.disponibile.set(false); // Browser senza WebAuthn.
    }
  }

  private cambioVisibilita(): void {
    if (document.visibilityState === 'hidden') {
      this.nascostaDalle = Date.now();
      return;
    }
    const da = this.nascostaDalle;
    this.nascostaDalle = null;
    if (da !== null && Date.now() - da >= BLOCCO_DOPO_MS && this.attivo()) {
      this.errore.set(false);
      this.bloccato.set(true);
    }
  }
}

import { Injectable, signal } from '@angular/core';
import { initializeApp } from 'firebase/app';
import {
  Auth, GoogleAuthProvider, User, createUserWithEmailAndPassword, getAuth,
  onAuthStateChanged, sendEmailVerification, sendPasswordResetEmail,
  signInWithEmailAndPassword, signInWithPopup, signOut,
} from 'firebase/auth';
import { environment } from '../../environments/environment';

export type EsitoLogin = 'ok' | 'annullato' | 'email-non-verificata';

/** Accesso con Firebase Authentication. La sessione è persistita da Firebase (IndexedDB). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly auth: Auth = getAuth(initializeApp(environment.firebase));
  readonly utente = signal<User | null>(null);
  /** Risolta alla prima notifica di Firebase: fino ad allora non si sa se c'è una sessione. */
  readonly pronto: Promise<void>;

  constructor() {
    this.pronto = new Promise((risolvi) => {
      onAuthStateChanged(this.auth, (u) => {
        this.utente.set(u);
        risolvi();
      });
    });
  }

  get autenticato(): boolean {
    return this.utente() !== null;
  }

  async token(): Promise<string | null> {
    return (await this.auth.currentUser?.getIdToken()) ?? null;
  }

  async loginGoogle(): Promise<EsitoLogin> {
    try {
      await signInWithPopup(this.auth, new GoogleAuthProvider());
      return 'ok';
    } catch (e) {
      const codice = (e as { code?: string }).code;
      if (codice === 'auth/popup-closed-by-user' || codice === 'auth/cancelled-popup-request') return 'annullato';
      throw e;
    }
  }

  async loginEmail(email: string, password: string): Promise<EsitoLogin> {
    const cred = await signInWithEmailAndPassword(this.auth, email, password);
    if (!cred.user.emailVerified) {
      await signOut(this.auth);
      return 'email-non-verificata';
    }
    return 'ok';
  }

  /** Crea l'account, invia l'email di verifica ed esce: si entra solo dopo la conferma. */
  async registra(email: string, password: string): Promise<void> {
    const cred = await createUserWithEmailAndPassword(this.auth, email, password);
    await sendEmailVerification(cred.user);
    await signOut(this.auth);
  }

  reimpostaPassword(email: string): Promise<void> {
    return sendPasswordResetEmail(this.auth, email);
  }

  esci(): Promise<void> {
    return signOut(this.auth);
  }
}

/** Messaggio in italiano per i codici di errore Firebase più comuni. */
export function messaggioErroreAuth(e: unknown): string {
  switch ((e as { code?: string }).code) {
    case 'auth/invalid-credential':
    case 'auth/wrong-password':
    case 'auth/user-not-found':
      return 'Email o password non corretti';
    case 'auth/email-already-in-use':
      return 'Esiste già un account con questa email';
    case 'auth/weak-password':
      return 'La password deve avere almeno 6 caratteri';
    case 'auth/invalid-email':
      return 'Indirizzo email non valido';
    case 'auth/too-many-requests':
      return 'Troppi tentativi: riprova tra qualche minuto';
    case 'auth/network-request-failed':
      return 'Connessione assente';
    default:
      return 'Operazione non riuscita, riprova';
  }
}

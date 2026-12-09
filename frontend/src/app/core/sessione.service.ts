import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { Me } from './modelli';

/** Profilo dell'utente (`/me`): aziende, ruoli, ruolo di piattaforma. */
@Injectable({ providedIn: 'root' })
export class SessioneService {
  private readonly http = inject(HttpClient);
  readonly me = signal<Me | null>(null);
  readonly gestore = computed(() => this.me()?.gestorePiattaforma ?? false);

  async carica(): Promise<Me> {
    const me = await firstValueFrom(this.http.get<Me>(`${environment.apiBase}/api/v1/me`));
    this.me.set(me);
    return me;
  }

  svuota(): void {
    this.me.set(null);
  }
}

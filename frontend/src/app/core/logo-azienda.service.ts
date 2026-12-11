import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, Signal, WritableSignal, inject, signal } from '@angular/core';
import { Preferences } from '@capacitor/preferences';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { IGNORA_404 } from './errori';

interface Copia { versione: string; dataUrl: string }

const chiave = (aziendaId: number) => `logoAzienda:${aziendaId}`;

/**
 * Logo delle aziende come data URL: un `<img src>` verso l'API non porterebbe il token. La copia in `Preferences`
 * vale finché la versione di `/me` non cambia e tiene visibile il logo anche offline.
 */
@Injectable({ providedIn: 'root' })
export class LogoAziendaService {
  private readonly http = inject(HttpClient);
  private readonly memoria = new Map<number, { versione: string; logo: WritableSignal<string | null> }>();
  private readonly nessuno = signal<string | null>(null).asReadonly();

  /** Si può chiamare da un `computed`: il segnale parte da null e si riempie quando il logo è disponibile. */
  logo(aziendaId: number, versione: string | null): Signal<string | null> {
    if (!versione) return this.nessuno;
    const presente = this.memoria.get(aziendaId);
    if (presente?.versione === versione) return presente.logo;
    const voce = { versione, logo: signal<string | null>(null) };
    this.memoria.set(aziendaId, voce);
    void this.carica(aziendaId, voce);
    return voce.logo;
  }

  /** Dopo un caricamento o una rimozione: la copia locale non vale più. */
  async invalida(aziendaId: number): Promise<void> {
    this.memoria.delete(aziendaId);
    await Preferences.remove({ key: chiave(aziendaId) });
  }

  private async carica(aziendaId: number, voce: { versione: string; logo: WritableSignal<string | null> }): Promise<void> {
    const copia = await this.leggi(aziendaId);
    if (copia?.versione === voce.versione) {
      voce.logo.set(copia.dataUrl);
      return;
    }
    try {
      const blob = await firstValueFrom(this.http.get(`${environment.apiBase}/api/v1/aziende/${aziendaId}/logo`, {
        responseType: 'blob', context: new HttpContext().set(IGNORA_404, true),
      }));
      const dataUrl = await inDataUrl(blob);
      // Nel frattempo il logo può essere stato invalidato: non si salva una copia superata.
      if (this.memoria.get(aziendaId) !== voce) return;
      voce.logo.set(dataUrl);
      await Preferences.set({ key: chiave(aziendaId), value: JSON.stringify({ versione: voce.versione, dataUrl }) })
        .catch(() => undefined); // spazio esaurito: si riscaricherà
    } catch {
      voce.logo.set(copia?.dataUrl ?? null);
      // Il prossimo che lo chiede riprova.
      if (this.memoria.get(aziendaId) === voce) this.memoria.delete(aziendaId);
    }
  }

  private async leggi(aziendaId: number): Promise<Copia | null> {
    try {
      const { value } = await Preferences.get({ key: chiave(aziendaId) });
      return value ? (JSON.parse(value) as Copia) : null;
    } catch {
      return null;
    }
  }
}

function inDataUrl(blob: Blob): Promise<string> {
  return new Promise((risolvi, rifiuta) => {
    const lettore = new FileReader();
    lettore.onload = () => risolvi(lettore.result as string);
    lettore.onerror = () => rifiuta(lettore.error);
    lettore.readAsDataURL(blob);
  });
}

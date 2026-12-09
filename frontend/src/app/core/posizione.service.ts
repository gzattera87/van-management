import { Injectable } from '@angular/core';
import { Capacitor } from '@capacitor/core';

import type { ClienteOperatore, IndirizzoOperatore } from './modelli';

const OPZIONI_GPS = { enableHighAccuracy: true, timeout: 5000, maximumAge: 60000 };

/**
 * App nativa: plugin Capacitor, caricato solo lì (pesa ~250 kB). Web/PWA: la stessa API del browser che il plugin
 * userebbe, senza scaricarlo.
 */
async function leggiPosizione(): Promise<{ latitude: number; longitude: number }> {
  if (Capacitor.isNativePlatform()) {
    const { Geolocation } = await import('@capacitor/geolocation');
    return (await Geolocation.getCurrentPosition(OPZIONI_GPS)).coords;
  }
  if (!('geolocation' in navigator)) throw new Error('Geolocalizzazione non disponibile');
  return new Promise((ok, ko) => navigator.geolocation.getCurrentPosition((p) => ok(p.coords), ko, OPZIONI_GPS));
}

/** Raggio entro cui un indirizzo cliente si considera "qui". */
export const SOGLIA_VICINO_METRI = 300;
const RAGGIO_TERRA_METRI = 6_371_000;

export interface Coordinate { latitudine: number; longitudine: number }
export interface IndirizzoVicino { cliente: ClienteOperatore; indirizzo: IndirizzoOperatore; metri: number }

const rad = (gradi: number) => (gradi * Math.PI) / 180;

/** Distanza in metri tra due punti sulla superficie terrestre (formula di Haversine). */
export function distanzaMetri(a: Coordinate, b: Coordinate): number {
  const dLat = rad(b.latitudine - a.latitudine);
  const dLon = rad(b.longitudine - a.longitudine);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.latitudine)) * Math.cos(rad(b.latitudine)) * Math.sin(dLon / 2) ** 2;
  return 2 * RAGGIO_TERRA_METRI * Math.asin(Math.min(1, Math.sqrt(h)));
}

/** L'indirizzo con coordinate più vicino entro la soglia, o null. */
export function indirizzoPiuVicino(clienti: ClienteOperatore[], qui: Coordinate, soglia = SOGLIA_VICINO_METRI): IndirizzoVicino | null {
  let migliore: IndirizzoVicino | null = null;
  for (const cliente of clienti) {
    for (const indirizzo of cliente.indirizzi) {
      if (indirizzo.latitudine === null || indirizzo.longitudine === null) continue;
      const metri = distanzaMetri(qui, { latitudine: indirizzo.latitudine, longitudine: indirizzo.longitudine });
      if (metri <= soglia && (!migliore || metri < migliore.metri)) migliore = { cliente, indirizzo, metri };
    }
  }
  return migliore;
}

/**
 * Posizione del dispositivo per proporre il cliente più vicino. Resta sul telefono: non viene inviata né salvata.
 * Se l'utente nega il permesso non lo si chiede più per tutta la sessione.
 */
@Injectable({ providedIn: 'root' })
export class PosizioneService {
  private negato = false;

  async posizione(): Promise<Coordinate | null> {
    if (this.negato) return null;
    try {
      const p = await leggiPosizione();
      return { latitudine: p.latitude, longitudine: p.longitude };
    } catch (e) {
      // Permesso negato (code 1 / "denied"): non si insiste. Timeout o GPS assente: si riproverà alla prossima apertura.
      const codice = (e as { code?: unknown })?.code;
      const messaggio = String((e as { message?: unknown })?.message ?? '');
      if (codice === 1 || codice === 'OS-PLUG-GLOC-0003' || /denied|permission/i.test(messaggio)) this.negato = true;
      return null;
    }
  }

  /** Il cliente più vicino tra quelli in cache, se entro 300 m. */
  async vicino(clienti: ClienteOperatore[]): Promise<IndirizzoVicino | null> {
    if (!clienti.some((c) => c.indirizzi.some((i) => i.latitudine !== null))) return null;
    const qui = await this.posizione();
    return qui ? indirizzoPiuVicino(clienti, qui) : null;
  }
}

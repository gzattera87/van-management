import { Injectable, inject } from '@angular/core';
import { Preferences } from '@capacitor/preferences';

import { AziendaCorrenteService } from './azienda-corrente.service';

/** Stato del modulo di un nuovo intervento, così com'è sullo schermo. */
export interface BozzaIntervento {
  data: string;
  clienteId: number | null;
  indirizzoId: number | null;
  righe: { tipoAttivitaId: number | null; minuti: number; descrizione: string }[];
  utilizzi: { attrezzaturaId: number; quantita: number | null; auto: boolean }[];
  mezzo: string;
  note: string;
  kmManuali: string | number;
  colleghiIds: number[];
  /** Altra persona per cui l'Amministratore sta registrando; assente = sé stesso. */
  dipendenteId?: number | null;
}

export const RITARDO_BOZZA_MS = 500;

/**
 * Bozza del nuovo intervento salvata sul dispositivo (Preferences) per azienda e dipendente: sopravvive alla
 * chiusura dell'app finché non si salva o si scarta.
 */
@Injectable({ providedIn: 'root' })
export class BozzaInterventoService {
  private readonly azienda = inject(AziendaCorrenteService);
  private timer?: ReturnType<typeof setTimeout>;

  private chiave(): string | null {
    const a = this.azienda.corrente();
    return a ? `bozza-intervento:${a.id}:${a.dipendenteId}` : null;
  }

  async leggi(): Promise<BozzaIntervento | null> {
    const key = this.chiave();
    if (!key) return null;
    try {
      const { value } = await Preferences.get({ key });
      return value ? (JSON.parse(value) as BozzaIntervento) : null;
    } catch {
      return null;
    }
  }

  /** Salvataggio con debounce: solo l'ultima modifica entro 500 ms viene scritta. */
  salva(b: BozzaIntervento): void {
    const key = this.chiave();
    if (!key) return;
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void Preferences.set({ key, value: JSON.stringify(b) }), RITARDO_BOZZA_MS);
  }

  async scarta(): Promise<void> {
    clearTimeout(this.timer);
    const key = this.chiave();
    if (key) await Preferences.remove({ key });
  }
}

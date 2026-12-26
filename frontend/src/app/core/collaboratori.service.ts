import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';

export interface PersonaRiepilogo {
  dipendenteId: number;
  nome: string;
  minutiAOre: number;
  minutiACorpo: number;
  minutiSenzaTariffa: number;
}

export interface RigaRiepilogo {
  soggettoId: number;
  fornitore: string;
  persone: PersonaRiepilogo[];
  aOre: number;
  aCorpo: number;
  maturato: number;
  fatturato: number;
  /** Maturato meno fatturato: positivo se c'è ancora da fatturare. */
  differenza: number;
  /** Ci sono ore senza tariffa: il maturato è più basso del vero. */
  parziale: boolean;
}

export interface RiepilogoCollaboratori {
  dal: string;
  al: string;
  righe: RigaRiepilogo[];
}

/** Compensi maturati dai collaboratori e fatture ricevute: solo Amministratore. */
@Injectable({ providedIn: 'root' })
export class CollaboratoriService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  /** @param dal @param al mesi compresi, yyyy-MM. */
  riepilogo(dal: string, al: string): Promise<RiepilogoCollaboratori> {
    return firstValueFrom(
      this.http.get<RiepilogoCollaboratori>(this.azienda.url('admin/collaboratori/riepilogo'), { params: { dal, al } }),
    );
  }
}

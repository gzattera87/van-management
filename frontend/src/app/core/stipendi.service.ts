import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';

export type TipoCompenso = 'Ordinario' | 'Tredicesima' | 'Quattordicesima' | 'Altro';

export interface Compenso {
  id: number;
  tipo: TipoCompenso;
  netto: number;
  lordo: number | null;
  costoAzienda: number | null;
  pagatoIl: string | null;
  note: string | null;
  incompleto: boolean;
}

export interface RigaStipendi {
  dipendenteId: number;
  nome: string;
  cognome: string;
  attivo: boolean;
  compensi: Compenso[];
}

export interface StipendiMese {
  anno: number;
  mese: number;
  righe: RigaStipendi[];
}

/** Con tutti i valori vuoti il server elimina il compenso. */
export interface CompensoInviato {
  dipendenteId: number;
  tipo: TipoCompenso;
  netto: number | null;
  lordo: number | null;
  costoAzienda: number | null;
  pagatoIl: string | null;
  note: string | null;
}

export interface CostoEffettivo {
  mesi: number;
  costoAzienda: number;
  minuti: number;
  costoOrario: number | null;
  costoInUso: number | null;
  propostaDal: string;
}

/** Compensi e costo orario effettivo dell'azienda corrente: solo Amministratore. */
@Injectable({ providedIn: 'root' })
export class StipendiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p: string): string {
    return this.azienda.url(`admin/${p}`);
  }

  mese(anno: number, mese: number): Promise<StipendiMese> {
    return firstValueFrom(this.http.get<StipendiMese>(this.url('stipendi'), { params: { anno, mese } }));
  }
  salva(anno: number, mese: number, righe: CompensoInviato[]): Promise<StipendiMese> {
    return firstValueFrom(this.http.put<StipendiMese>(this.url(`stipendi/${anno}/${mese}`), { righe }));
  }
  paga(ids: number[], data: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(this.url('stipendi/paga'), { ids, data }));
  }
  costoEffettivo(dipendenteId: number): Promise<CostoEffettivo> {
    return firstValueFrom(this.http.get<CostoEffettivo>(this.url(`dipendenti/${dipendenteId}/costo-effettivo`)));
  }
}

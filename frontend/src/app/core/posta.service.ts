import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';

export type ProviderPosta = 'Gmail' | 'Microsoft365';

export interface ImpostazioniPosta {
  provider: ProviderPosta;
  server: string;
  porta: number;
  utente: string;
  mittente: string;
  nomeMittente: string | null;
  ccn: string | null;
  passwordImpostata: boolean;
}

export type ImpostazioniPostaRichiesta = Omit<ImpostazioniPosta, 'passwordImpostata'> & {
  /** Null: resta quella salvata. */
  password: string | null;
};

/** Valori proposti scegliendo il provider; server e porta restano modificabili. */
export const SERVER_POSTA: Record<ProviderPosta, { server: string; porta: number }> = {
  Gmail: { server: 'smtp.gmail.com', porta: 587 },
  Microsoft365: { server: 'smtp.office365.com', porta: 587 },
};

/** Posta in uscita dell'azienda corrente (solo Amministratore). */
@Injectable({ providedIn: 'root' })
export class PostaService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p = ''): string {
    return this.azienda.url(`admin/impostazioni/posta${p}`);
  }

  /** Null: non ancora configurata. */
  impostazioni(): Promise<ImpostazioniPosta | null> {
    return firstValueFrom(this.http.get<ImpostazioniPosta | null>(this.url()));
  }
  salva(x: ImpostazioniPostaRichiesta): Promise<ImpostazioniPosta> {
    return firstValueFrom(this.http.put<ImpostazioniPosta>(this.url(), x));
  }
  /** Spedisce all'indirizzo di chi la chiede, con la configurazione salvata. */
  prova(): Promise<void> {
    return firstValueFrom(this.http.post<void>(this.url('/prova'), {}));
  }
}

import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { StatoPeriodo, TipoAnomalia, TipoAssenza } from './ore.service';

export interface MeseAnno {
  mese: number;
  stato: StatoPeriodo;
  registrazioni: number;
  minuti: number;
}

export interface Anomalia {
  chiave: string;
  tipo: TipoAnomalia;
  descrizione: string;
  bloccante: boolean;
  data: string | null;
  dipendenteId: number | null;
}

export interface RegistroPeriodo {
  daStato: StatoPeriodo;
  aStato: StatoPeriodo;
  motivo: string | null;
  dipendente: string;
  il: string;
}

export interface Periodo {
  anno: number;
  mese: number;
  stato: StatoPeriodo;
  chiusoIl: string | null;
  registro: RegistroPeriodo[];
  kpi: { registrazioni: number; minuti: number; minutiAttivitaInterne: number; dipendenti: number };
  anomalie: Anomalia[];
  anomalieIgnorate: number;
}

interface TotaliOre {
  minutiLavorati: number;
  assenze: { tipo: TipoAssenza; minuti: number }[];
  minutiTotali: number;
}

interface RigaProspetto {
  id: number;
  nome: string;
  oreGiornata: number;
  totali: TotaliOre;
}

export interface Prospetto {
  anno: number;
  mese: number;
  provvisorio: boolean;
  dipendenti: RigaProspetto[];
  /** Fuori dai totali e dall'Excel. */
  collaboratori: RigaProspetto[];
  totali: TotaliOre;
}

/** Stati dei mesi, anomalie, chiusura e prospetto per il consulente: area amministrativa. */
@Injectable({ providedIn: 'root' })
export class PeriodiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(percorso = ''): string {
    return this.azienda.url(`admin/periodi${percorso}`);
  }

  anno(anno: number): Promise<MeseAnno[]> {
    return firstValueFrom(this.http.get<MeseAnno[]>(this.url(), { params: new HttpParams({ fromObject: { anno } }) }));
  }

  periodo(anno: number, mese: number): Promise<Periodo> {
    return firstValueFrom(this.http.get<Periodo>(this.url(`/${anno}/${mese}`)));
  }

  avviaVerifica(anno: number, mese: number): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url(`/${anno}/${mese}/avvia-verifica`), {}));
  }

  riapriModifiche(anno: number, mese: number): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url(`/${anno}/${mese}/riapri-modifiche`), {}));
  }

  riapri(anno: number, mese: number, motivo: string): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url(`/${anno}/${mese}/riapri`), { motivo }));
  }

  chiudi(anno: number, mese: number, confermaAnomalie: boolean): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url(`/${anno}/${mese}/chiudi`), { confermaAnomalie }));
  }

  ignora(anno: number, mese: number, chiave: string): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url(`/${anno}/${mese}/anomalie/${encodeURIComponent(chiave)}/ignora`), {}));
  }

  prospetto(anno: number, mese: number): Promise<Prospetto> {
    return firstValueFrom(
      this.http.get<Prospetto>(this.azienda.url('admin/prospetto-ore'), { params: new HttpParams({ fromObject: { anno, mese } }) }),
    );
  }

  async prospettoExcel(anno: number, mese: number): Promise<FileScaricato> {
    const r = await firstValueFrom(
      this.http.get(this.azienda.url('admin/prospetto-ore/excel'), {
        params: new HttpParams({ fromObject: { anno, mese } }),
        observe: 'response',
        responseType: 'blob',
      }),
    );
    return {
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `Ore_${anno}-${String(mese).padStart(2, '0')}.xlsx`),
    };
  }
}

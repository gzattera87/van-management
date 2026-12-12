import { Injectable, inject } from '@angular/core';
import { AnagraficheService } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';

/** Una persona scelta nel filtro della scheda Oggi o nel campo "Persona" del modulo di aggiunta. */
export interface PersonaScelta {
  id: number;
  nome: string;
}

/**
 * Le persone per cui l'Amministratore può registrare: se stesso e i dipendenti attivi che registrano ore. Si leggono
 * una volta per azienda; per l'Operatore l'elenco è vuoto.
 */
@Injectable({ providedIn: 'root' })
export class PersoneService {
  private readonly anagrafiche = inject(AnagraficheService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly cache = new Map<number, Promise<PersonaScelta[]>>();

  /** Sé stesso per primo, poi gli altri in ordine alfabetico. */
  elenco(): Promise<PersonaScelta[]> {
    const aziendaId = this.azienda.aziendaId();
    const proprioId = this.azienda.corrente()?.dipendenteId;
    if (aziendaId === null || proprioId === undefined || !this.azienda.amministratore()) return Promise.resolve([]);
    let p = this.cache.get(aziendaId);
    if (!p) {
      p = this.anagrafiche.dipendenti().then((tutti) => {
        const nome = (d: { nome: string; cognome: string }) => `${d.nome} ${d.cognome}`.trim();
        const io = tutti.find((d) => d.id === proprioId);
        const altri = tutti
          .filter((d) => d.id !== proprioId && d.attivo && d.registraOre)
          .map((d) => ({ id: d.id, nome: nome(d) }))
          .sort((a, b) => a.nome.localeCompare(b.nome, 'it'));
        return [{ id: proprioId, nome: io ? `${nome(io)} (io)` : 'Io' }, ...altri];
      });
      this.cache.set(aziendaId, p);
      p.catch(() => this.cache.delete(aziendaId));
    }
    return p;
  }
}

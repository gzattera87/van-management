import type { Type } from '@angular/core';
import type { Routes } from '@angular/router';

import {
  authGuard,
  importazionePermessa,
  paginaIniziale,
  soloAmministratore,
  soloGestione,
  soloGestore,
  soloOfficina,
  soloOspiteGuard,
} from './core/guards';

const dipendente = () => import('./pagine/gestione/dipendente.page').then((m) => m.DipendentePage);
const articolo = () => import('./pagine/gestione/articolo.page').then((m) => m.ArticoloPage);
const listinoVendita = (): Promise<Type<unknown>> =>
  import('./pagine/gestione/listino-vendita.page').then((m) => m.ListinoVenditaPage);
const lavorazione = () => import('./pagine/gestione/tipo-lavorazione.page').then((m) => m.TipoLavorazionePage);
const aliquota = () => import('./pagine/gestione/aliquota-iva.page').then((m) => m.AliquotaIvaPage);
const condizione = () => import('./pagine/gestione/condizione-pagamento.page').then((m) => m.CondizionePagamentoPage);
const modalita = () => import('./pagine/gestione/scheda-modalita.page').then((m) => m.SchedaModalitaPage);
const unita = () => import('./pagine/gestione/unita.page').then((m) => m.UnitaPage);
const soggetto = () => import('./pagine/gestione/soggetto.page').then((m) => m.SoggettoPage);
const veicolo = () => import('./pagine/gestione/veicolo.page').then((m) => m.VeicoloPage);
const commessa = () => import('./pagine/gestione/commessa.page').then((m) => m.CommessaPage);
const fattura = () => import('./pagine/gestione/fattura.page').then((m) => m.FatturaPage);
const preventivo = () => import('./pagine/gestione/preventivo.page').then((m) => m.PreventivoPage);
const ordine = () => import('./pagine/gestione/ordine.page').then((m) => m.OrdinePage);

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [soloOspiteGuard],
    loadComponent: () => import('./pagine/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'registrazione',
    canActivate: [soloOspiteGuard],
    loadComponent: () => import('./pagine/registrazione/registrazione.page').then((m) => m.RegistrazionePage),
  },
  {
    path: 'password-dimenticata',
    canActivate: [soloOspiteGuard],
    loadComponent: () =>
      import('./pagine/password-dimenticata/password-dimenticata.page').then((m) => m.PasswordDimenticataPage),
  },
  {
    path: 'non-abilitato',
    loadComponent: () => import('./pagine/non-abilitato/non-abilitato.page').then((m) => m.NonAbilitatoPage),
  },
  // Fuori dalla shell e senza authGuard: la pagina ricorda il codice e manda al login chi non ha la sessione.
  { path: 'invito/:codice', loadComponent: () => import('./pagine/invito/invito.page').then((m) => m.InvitoPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./pagine/shell/shell.page').then((m) => m.ShellPage),
    children: [
      // Guard e non redirectTo: i redirect sono valutati prima dei guard, quando /me non è ancora caricato.
      { path: '', pathMatch: 'full', canActivate: [paginaIniziale], children: [] },
      {
        path: 'gestione',
        pathMatch: 'full',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/inizio.page').then((m) => m.InizioPage),
      },
      {
        path: 'gestione/pianificazione',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/pianificazione.page').then((m) => m.PianificazionePage),
      },
      {
        path: 'gestione/ore',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/gestione/ore-mese.page').then((m) => m.OreMesePage),
      },
      { path: 'profilo', loadComponent: () => import('./pagine/profilo/profilo.page').then((m) => m.ProfiloPage) },
      {
        path: 'gestione/soggetti',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/soggetti.page').then((m) => m.SoggettiPage),
      },
      { path: 'gestione/soggetti/nuovo', canActivate: [soloGestione], loadComponent: soggetto },
      { path: 'gestione/soggetti/:id', canActivate: [soloGestione], loadComponent: soggetto },
      {
        path: 'gestione/veicoli',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/veicoli.page').then((m) => m.VeicoliPage),
      },
      { path: 'gestione/veicoli/nuovo', canActivate: [soloGestione], loadComponent: veicolo },
      { path: 'gestione/veicoli/:id', canActivate: [soloGestione], loadComponent: veicolo },
      {
        path: 'gestione/preventivi',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/preventivi.page').then((m) => m.PreventiviPage),
      },
      {
        path: 'gestione/preventivi/nuovo',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/preventivo-nuovo.page').then((m) => m.PreventivoNuovoPage),
      },
      { path: 'gestione/preventivi/:id', canActivate: [soloGestione], loadComponent: preventivo },
      {
        path: 'gestione/commesse',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/commesse.page').then((m) => m.CommessePage),
      },
      {
        path: 'gestione/commesse/nuova',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/commessa-nuova.page').then((m) => m.CommessaNuovaPage),
      },
      { path: 'gestione/commesse/:id', canActivate: [soloGestione], loadComponent: commessa },
      {
        path: 'gestione/stipendi',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/gestione/stipendi.page').then((m) => m.StipendiPage),
      },
      {
        path: 'gestione/dipendenti',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/gestione/dipendenti.page').then((m) => m.DipendentiPage),
      },
      {
        path: 'gestione/collaboratori',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/gestione/collaboratori.page').then((m) => m.CollaboratoriPage),
      },
      { path: 'gestione/dipendenti/nuovo', canActivate: [soloAmministratore], loadComponent: dipendente },
      { path: 'gestione/dipendenti/:id', canActivate: [soloAmministratore], loadComponent: dipendente },
      {
        path: 'gestione/unita-misura',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/unita-misura.page').then((m) => m.UnitaMisuraPage),
      },
      { path: 'gestione/unita-misura/nuova', canActivate: [soloGestione], loadComponent: unita },
      { path: 'gestione/unita-misura/:id', canActivate: [soloGestione], loadComponent: unita },
      {
        path: 'gestione/articoli',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/articoli.page').then((m) => m.ArticoliPage),
      },
      {
        path: 'gestione/articoli/listino',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/listino.page').then((m) => m.ListinoPage),
      },
      { path: 'gestione/articoli/nuovo', canActivate: [soloGestione], loadComponent: articolo },
      { path: 'gestione/articoli/:id', canActivate: [soloGestione], loadComponent: articolo },
      {
        path: 'gestione/listini',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/listini.page').then((m) => m.ListiniPage),
      },
      { path: 'gestione/listini/nuovo', canActivate: [soloGestione], loadComponent: listinoVendita },
      { path: 'gestione/listini/:id', canActivate: [soloGestione], loadComponent: listinoVendita },
      {
        path: 'gestione/magazzino',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/magazzino.page').then((m) => m.MagazzinoPage),
      },
      {
        path: 'gestione/magazzino/:id',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/magazzino-articolo.page').then((m) => m.MagazzinoArticoloPage),
      },
      {
        path: 'gestione/acquisti',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/acquisti.page').then((m) => m.AcquistiPage),
      },
      {
        path: 'gestione/acquisti/nuovo',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/ordine-nuovo.page').then((m) => m.OrdineNuovoPage),
      },
      { path: 'gestione/acquisti/:id', canActivate: [soloGestione], loadComponent: ordine },
      {
        path: 'gestione/configurazione',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/configurazione.page').then((m) => m.ConfigurazionePage),
      },
      {
        path: 'gestione/modelli-fascicolo',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/modelli-fascicolo.page').then((m) => m.ModelliFascicoloPage),
      },
      {
        path: 'gestione/categorie-articolo',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/categorie.page').then((m) => m.CategoriePage),
      },
      {
        path: 'gestione/tipi-lavorazione',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/tipi-lavorazione.page').then((m) => m.TipiLavorazionePage),
      },
      { path: 'gestione/tipi-lavorazione/nuovo', canActivate: [soloAmministratore], loadComponent: lavorazione },
      { path: 'gestione/tipi-lavorazione/:id', canActivate: [soloGestione], loadComponent: lavorazione },
      {
        path: 'gestione/fatture',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/fatture.page').then((m) => m.FatturePage),
      },
      { path: 'gestione/fatture/nuova', canActivate: [soloGestione], loadComponent: fattura },
      { path: 'gestione/fatture/:id', canActivate: [soloGestione], loadComponent: fattura },
      {
        path: 'gestione/scadenzario',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/scadenzario.page').then((m) => m.ScadenzarioPage),
      },
      {
        path: 'gestione/fatture-fornitori',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/fatture-fornitori.page').then((m) => m.FattureFornitoriPage),
      },
      {
        path: 'gestione/risultati',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/gestione/risultati.page').then((m) => m.RisultatiPage),
      },
      {
        path: 'gestione/aliquote-iva',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/aliquote-iva.page').then((m) => m.AliquoteIvaPage),
      },
      { path: 'gestione/aliquote-iva/nuova', canActivate: [soloAmministratore], loadComponent: aliquota },
      { path: 'gestione/aliquote-iva/:id', canActivate: [soloGestione], loadComponent: aliquota },
      {
        path: 'gestione/condizioni-pagamento',
        canActivate: [soloGestione],
        loadComponent: () =>
          import('./pagine/gestione/condizioni-pagamento.page').then((m) => m.CondizioniPagamentoPage),
      },
      { path: 'gestione/condizioni-pagamento/nuova', canActivate: [soloAmministratore], loadComponent: condizione },
      { path: 'gestione/condizioni-pagamento/:id', canActivate: [soloGestione], loadComponent: condizione },
      {
        path: 'gestione/modalita-pagamento',
        canActivate: [soloGestione],
        loadComponent: () => import('./pagine/gestione/modalita-pagamento.page').then((m) => m.ModalitaPagamentoPage),
      },
      { path: 'gestione/modalita-pagamento/nuova', canActivate: [soloAmministratore], loadComponent: modalita },
      { path: 'gestione/modalita-pagamento/:id', canActivate: [soloGestione], loadComponent: modalita },
      {
        path: 'gestione/importa/:anagrafica',
        canActivate: [importazionePermessa],
        loadComponent: () => import('./pagine/gestione/importazione.page').then((m) => m.ImportazionePage),
      },
      {
        path: 'gestione/impostazioni',
        canActivate: [soloAmministratore],
        loadComponent: () => import('./pagine/impostazioni/impostazioni.page').then((m) => m.ImpostazioniPage),
      },
      {
        path: 'gestione/piattaforma',
        canActivate: [soloGestore],
        loadComponent: () => import('./pagine/piattaforma/piattaforma.page').then((m) => m.PiattaformaPage),
      },
      {
        path: 'officina',
        canActivate: [soloOfficina],
        loadComponent: () => import('./pagine/officina/officina.page').then((m) => m.OfficinaPage),
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'oggi' },
          {
            path: 'oggi',
            loadComponent: () => import('./pagine/officina/oggi-officina.page').then((m) => m.OggiOfficinaPage),
          },
          {
            path: 'registra',
            loadComponent: () => import('./pagine/officina/registra-ore.page').then((m) => m.RegistraOrePage),
          },
          {
            path: 'storico',
            loadComponent: () => import('./pagine/officina/storico-officina.page').then((m) => m.StoricoOfficinaPage),
          },
          {
            path: 'lavori',
            loadComponent: () => import('./pagine/officina/lavori-officina.page').then((m) => m.LavoriOfficinaPage),
          },
          {
            path: 'lavori/:id',
            loadComponent: () => import('./pagine/officina/lavoro-officina.page').then((m) => m.LavoroOfficinaPage),
          },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];

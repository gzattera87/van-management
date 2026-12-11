import type { Routes } from '@angular/router';
import { authGuard, aziendaDaLink, schedaIniziale, soloAmministratore, soloGestore, soloOspiteGuard } from './core/guards';

const intervento = () => import('./pagine/intervento/intervento.page').then((m) => m.InterventoPage);

export const routes: Routes = [
  { path: 'login', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/login/login.page').then((m) => m.LoginPage) },
  { path: 'registrazione', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/registrazione/registrazione.page').then((m) => m.RegistrazionePage) },
  { path: 'password-dimenticata', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/password-dimenticata/password-dimenticata.page').then((m) => m.PasswordDimenticataPage) },
  { path: 'non-abilitato', loadComponent: () => import('./pagine/non-abilitato/non-abilitato.page').then((m) => m.NonAbilitatoPage) },
  // Fuori dalla shell e senza authGuard: la pagina ricorda il codice e manda al login chi non ha la sessione.
  { path: 'invito/:codice', loadComponent: () => import('./pagine/invito/invito.page').then((m) => m.InvitoPage) },
  {
    path: '',
    canActivate: [authGuard],
    canActivateChild: [aziendaDaLink],
    loadComponent: () => import('./pagine/shell/shell.page').then((m) => m.ShellPage),
    children: [
      // Guard e non redirectTo: i redirect sono valutati prima dei guard, quando /me non è ancora caricato.
      { path: '', pathMatch: 'full', canActivate: [schedaIniziale], children: [] },
      { path: 'oggi', loadComponent: () => import('./pagine/oggi/oggi.page').then((m) => m.OggiPage) },
      { path: 'oggi/nuovo', loadComponent: intervento },
      // Il "+" di Oggi: stesso modulo, con la scheda per ferie e permessi.
      { path: 'oggi/aggiungi', data: { schede: true }, loadComponent: intervento },
      { path: 'oggi/:id', loadComponent: intervento },
      { path: 'storico', loadComponent: () => import('./pagine/storico/storico.page').then((m) => m.StoricoPage) },
      { path: 'pianificazione', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/pianificazione/pianificazione.page').then((m) => m.PianificazionePage) },
      { path: 'gestione', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/gestione/gestione.page').then((m) => m.GestionePage) },
      { path: 'mese', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/mese/mese.page').then((m) => m.MesePage) },
      { path: 'mese/interventi', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/mese/mese-interventi.page').then((m) => m.MeseInterventiPage) },
      { path: 'mese/intervento/:id', canActivate: [soloAmministratore], data: { admin: true }, loadComponent: intervento },
      { path: 'mese/cliente/:clienteId', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/mese/report-cliente.page').then((m) => m.ReportClientePage) },
      { path: 'dashboard', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/dashboard/dashboard.page').then((m) => m.DashboardPage) },
      { path: 'anagrafiche', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/anagrafiche/anagrafiche.page').then((m) => m.AnagrafichePage) },
      { path: 'anagrafiche/importa/:anagrafica', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/anagrafiche/importazione.page').then((m) => m.ImportazionePage) },
      { path: 'impostazioni', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/impostazioni/impostazioni.page').then((m) => m.ImpostazioniPage) },
      { path: 'piattaforma', canActivate: [soloGestore], loadComponent: () => import('./pagine/piattaforma/piattaforma.page').then((m) => m.PiattaformaPage) },
    ],
  },
  { path: '**', redirectTo: '' },
];

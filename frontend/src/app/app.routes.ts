import type { Routes } from '@angular/router';
import { authGuard, schedaIniziale, soloAmministratore, soloGestore, soloOspiteGuard } from './core/guards';

const vuota = () => import('./pagine/vuota/vuota.page').then((m) => m.VuotaPage);

export const routes: Routes = [
  { path: 'login', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/login/login.page').then((m) => m.LoginPage) },
  { path: 'registrazione', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/registrazione/registrazione.page').then((m) => m.RegistrazionePage) },
  { path: 'password-dimenticata', canActivate: [soloOspiteGuard], loadComponent: () => import('./pagine/password-dimenticata/password-dimenticata.page').then((m) => m.PasswordDimenticataPage) },
  { path: 'non-abilitato', loadComponent: () => import('./pagine/non-abilitato/non-abilitato.page').then((m) => m.NonAbilitatoPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./pagine/shell/shell.page').then((m) => m.ShellPage),
    children: [
      // Guard e non redirectTo: i redirect sono valutati prima dei guard, quando /me non è ancora caricato.
      { path: '', pathMatch: 'full', canActivate: [schedaIniziale], children: [] },
      { path: 'oggi', loadComponent: vuota, data: { titolo: 'Oggi' } },
      { path: 'storico', loadComponent: vuota, data: { titolo: 'Storico' } },
      { path: 'mese', canActivate: [soloAmministratore], loadComponent: vuota, data: { titolo: 'Mese' } },
      { path: 'anagrafiche', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/anagrafiche/anagrafiche.page').then((m) => m.AnagrafichePage) },
      { path: 'impostazioni', canActivate: [soloAmministratore], loadComponent: () => import('./pagine/impostazioni/impostazioni.page').then((m) => m.ImpostazioniPage) },
      { path: 'piattaforma', canActivate: [soloGestore], loadComponent: () => import('./pagine/piattaforma/piattaforma.page').then((m) => m.PiattaformaPage) },
    ],
  },
  { path: '**', redirectTo: '' },
];

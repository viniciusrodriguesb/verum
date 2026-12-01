import { Routes } from '@angular/router';

export const ROTAS_RADAR: Routes = [
  {
    path: 'em-preparacao',
    title: 'Radar em preparação — Verum',
    loadComponent: () =>
      import('./em-preparacao/em-preparacao').then((m) => m.RadarEmPreparacaoComponent),
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'em-preparacao',
  },
  { path: '**', redirectTo: 'em-preparacao' },
];

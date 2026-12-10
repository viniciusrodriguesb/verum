import { Route, Routes } from '@angular/router';
import { autenticadoGuard } from './core/autenticacao/guards/autenticado.guard';

const paginasInstitucionais = [
  { pagina: 'ranking', titulo: 'Como funciona o ranking' },
  { pagina: 'termos', titulo: 'Termos de uso' },
  { pagina: 'privacidade', titulo: 'Política de privacidade' },
];

export const routes: Routes = [
  {
    path: 'institucional',
    children: paginasInstitucionais.map(({ pagina, titulo }): Route => ({
      path: pagina,
      title: `${titulo} — Verum`,
      data: { pagina, titulo },
      loadComponent: () =>
        import('./domain/institucional/institucional').then((m) => m.InstitucionalComponent),
    })),
  },
  {
    path: 'conta',
    title: 'Minha conta — Verum',
    canActivate: [autenticadoGuard],
    loadComponent: () =>
      import('./domain/conta/minha-conta/minha-conta').then(
        (componente) => componente.MinhaContaComponent,
      ),
  },
  {
    path: '',
    pathMatch: 'full',
    title: 'Verum — Encontre o preço justo',
    loadComponent: () =>
      import('./domain/busca/inicio/inicio').then((componente) => componente.InicioComponent),
  },
  {
    path: 'busca/processamento',
    loadComponent: () =>
      import('./domain/busca/processamento/processamento').then(
        (componente) => componente.ProcessamentoComponent,
      ),
  },
  {
    path: 'busca/resultado',
    loadComponent: () =>
      import('./domain/busca/resultados/resultados').then(
        (componente) => componente.ResultadosComponent,
      ),
  },
  {
    path: 'radar',
    loadChildren: () => import('@domain/radar/radar.routes').then((rotas) => rotas.ROTAS_RADAR),
  },
  { path: 'busca', pathMatch: 'full', redirectTo: '' },
  { path: '**', redirectTo: '' },
];

import { DOCUMENT, ViewportScroller, registerLocaleData } from '@angular/common';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import localePtBr from '@angular/common/locales/pt';
import {
  ApplicationConfig,
  inject,
  LOCALE_ID,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  withInMemoryScrolling,
  withViewTransitions,
} from '@angular/router';
import { routes } from './app.routes';
import { autenticacaoInterceptor } from './core/autenticacao/interceptors/autenticacao.interceptor';
import { AutenticacaoService } from './core/autenticacao/services/autenticacao.service';
import { ContaService } from './core/autenticacao/services/conta.service';
import { errosApiInterceptor } from './shared/interceptors/erros-api.interceptor';

registerLocaleData(localePtBr);

function rotaAtiva(rota: ActivatedRouteSnapshot): ActivatedRouteSnapshot {
  while (rota.firstChild) {
    rota = rota.firstChild;
  }

  return rota;
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideAppInitializer(() => {
      const documento = inject(DOCUMENT);

      inject(ViewportScroller).setOffset(() => [
        0,
        (documento.querySelector('verum-header')?.getBoundingClientRect().height ?? 0) + 12,
      ]);

      const autenticacao = inject(AutenticacaoService);

      const conta = inject(ContaService);

      return autenticacao.inicializar().then(async () => {
        if (autenticacao.autenticado()) {
          try {
            await conta.sincronizar();
          } catch {
            // O interceptor apresenta o erro; falha na API não impede a navegação pública.
          }
        }
      });
    }),
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(withInterceptors([errosApiInterceptor, autenticacaoInterceptor])),
    provideRouter(
      routes,
      withInMemoryScrolling({ anchorScrolling: 'enabled', scrollPositionRestoration: 'enabled' }),
      withViewTransitions({
        skipInitialTransition: true,
        onViewTransitionCreated: ({ from, to, transition }) => {
          if (
            rotaAtiva(from).routeConfig === rotaAtiva(to).routeConfig ||
            to.fragment ||
            globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches
          ) {
            transition.skipTransition();
          }
        },
      }),
    ),
    {
      provide: LOCALE_ID,
      useValue: 'pt-BR',
    },
  ],
};

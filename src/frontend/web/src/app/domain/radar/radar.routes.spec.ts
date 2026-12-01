import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { RadarEmPreparacaoComponent } from './em-preparacao/em-preparacao';
import { ROTAS_RADAR } from './radar.routes';

describe('Radar em preparação', () => {
  for (const autenticado of [false, true]) {
    for (const rota of ['/radar', '/radar/criar?oferta=teste', '/radar/rota-antiga']) {
      it(`bloqueia ${rota} com autenticação ${autenticado}`, async () => {
        TestBed.configureTestingModule({
          providers: [
            provideRouter([{ path: 'radar', children: ROTAS_RADAR }]),
            {
              provide: AutenticacaoService,
              useValue: { autenticado: signal(autenticado), nome: signal('Teste') },
            },
          ],
        });

        const harness = await RouterTestingHarness.create();

        await harness.navigateByUrl(rota, RadarEmPreparacaoComponent);

        expect(harness.routeNativeElement?.textContent).toContain(
          'O Radar ainda não está disponível',
        );
        expect(harness.routeNativeElement?.querySelector('form')).toBeNull();
      });
    }
  }
});

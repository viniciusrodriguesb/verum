import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { ComparativoPlanosComponent } from './comparativo-planos';

describe('Comparativo público de planos', () => {
  it('mantém o Verum Plus sem preço e sem botão mesmo se a API enviar valor e disponibilidade', async () => {
    TestBed.configureTestingModule({
      imports: [ComparativoPlanosComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AutenticacaoService, useValue: { autenticado: signal(false) } },
      ],
    });

    const fixture = TestBed.createComponent(ComparativoPlanosComponent);

    const http = TestBed.inject(HttpTestingController);

    fixture.detectChanges();
    http.expectOne('/api/v1/assinaturas/comparativo').flush([
      {
        codigo: 'VISITANTE',
        buscasDiarias: 2,
        exigeConta: false,
        valorMensal: 0,
        moeda: 'BRL',
        contratacaoDisponivel: false,
        limiteRadares: 0,
        intervaloRadarMinutos: 0,
        radarDisponivel: false,
      },
      {
        codigo: 'VERUM_PLUS',
        buscasDiarias: 42,
        exigeConta: true,
        valorMensal: 39.9,
        moeda: 'BRL',
        contratacaoDisponivel: true,
        limiteRadares: 8,
        intervaloRadarMinutos: 120,
        radarDisponivel: true,
      },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();

    fixture.detectChanges();

    const cards = fixture.nativeElement.querySelectorAll('article');

    expect(cards[0].textContent).toContain('2 buscas por dia');
    expect(cards[1].textContent).toContain('42 buscas por dia');
    expect(cards[1].textContent).toContain('Radar em preparação');
    expect(cards[1].textContent).not.toContain('R$');
    expect(cards[1].textContent).toContain('Contratação indisponível');
    expect(cards[1].querySelector('button')).toBeNull();
    http.verify();
    fixture.destroy();
  });
});

import { AUTENTICACAO_CONFIG } from '@core/autenticacao/configuracoes/autenticacao.config';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';

import { BuscaConsulta } from '../dtos/busca-consulta.dto';
import { BuscasService } from '../services/buscas.service';
import { ResultadosComponent } from './resultados';

describe('validade das ofertas na listagem', () => {
  afterEach(() => vi.useRealTimers());

  it('atualiza o aviso sem mudar o status nem refazer a busca', async () => {
    vi.useFakeTimers();

    vi.setSystemTime(new Date('2026-10-12T12:00:00Z'));

    const resultado: BuscaConsulta = {
      id: 'busca-1',
      status: 'Concluida',
      etapa: 'Resultado',
      parcial: false,
      motivo: null,
      codigoErro: null,
      fontesConsultadas: 1,
      fontesComSucesso: 1,
      fontesComFalha: 0,
      ofertas: [
        {
          ofertaId: 'oferta-1',
          varianteId: 'variante-1',
          nome: 'iPhone 17',
          url: 'https://www.kabum.com.br/produto/1',
          preco: 5000,
          condicaoPreco: 'No PIX',
          imagemUrl: null,
          fonte: 'kabum',
          observadaEm: '2026-10-12T11:45:05Z',
          validaAte: '2026-10-12T12:00:05Z',
          posicao: 1,
          pontuacao: 80,
          explicacao: 'Oferta observada',
          pontuacaoPreco: 100,
          pontuacaoConfianca: 50,
          pontuacaoAtualizacao: 100,
        },
      ],
    };

    const resposta = new Subject<BuscaConsulta>();

    const obter = vi.fn(() => resposta);

    TestBed.configureTestingModule({
      imports: [ResultadosComponent],
      providers: [
        {
          provide: AUTENTICACAO_CONFIG,
          useValue: { url: 'https://login.example.test', realm: 'teste', clientId: 'teste-web' },
        },
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap: of(convertToParamMap({ id: 'busca-1', q: 'iphone 17' })) },
        },
        { provide: BuscasService, useValue: { obter } },
      ],
    });

    const fixture = TestBed.createComponent(ResultadosComponent);

    fixture.detectChanges();

    const pagina = fixture.nativeElement as HTMLElement;

    expect(pagina.textContent).toContain('Carregando ofertas…');
    expect(pagina.textContent).not.toContain('Nenhuma oferta disponível');

    resposta.next(resultado);
    fixture.detectChanges();

    expect(pagina.textContent).not.toContain('validade vencida');

    const minimo = pagina.querySelector<HTMLInputElement>('[formcontrolname="precoMinimo"]')!;

    minimo.value = '6000';
    minimo.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(pagina.textContent).toContain('Filtros (1)');
    expect(pagina.textContent).toContain('Nenhuma oferta nesta faixa de preço');

    const limpar = Array.from(pagina.querySelectorAll('button')).find(
      (botao) => botao.textContent.trim() === 'Limpar filtros',
    );

    limpar?.click();
    fixture.detectChanges();

    expect(pagina.textContent).not.toContain('Filtros (1)');
    expect(pagina.querySelector('verum-cartao-oferta')).not.toBeNull();

    await vi.advanceTimersByTimeAsync(10000);

    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('validade vencida');

    expect(fixture.nativeElement.textContent).toContain('Ver na loja');

    expect(resultado.status).toBe('Concluida');

    expect(obter).toHaveBeenCalledOnce();

    fixture.destroy();
  });
});

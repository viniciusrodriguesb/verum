import { AUTENTICACAO_CONFIG } from '@core/autenticacao/configuracoes/autenticacao.config';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Observable, Subject, of } from 'rxjs';

import { BuscaConsulta } from '../dtos/busca-consulta.dto';
import { OfertaResultado } from '../dtos/oferta-resultado.dto';
import { BuscasService } from '../services/buscas.service';
import { ResultadosComponent } from './resultados';

function configurarResultados(
  obter: (id: string) => Observable<BuscaConsulta>,
  rota = of(convertToParamMap({ id: 'busca-1', q: 'iphone 17' })),
  acompanharAtualizacao = vi.fn(),
) {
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
        useValue: { queryParamMap: rota },
      },
      { provide: BuscasService, useValue: { obter, acompanharAtualizacao } },
    ],
  });
}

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

    configurarResultados(obter);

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
    expect(pagina.textContent).toContain('Nenhuma oferta com estes filtros');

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

describe('filtros da listagem', () => {
  function oferta(
    posicao: number,
    versaoProduto: string | null,
    host: string,
    condicaoProduto: string | null,
  ): OfertaResultado {
    return {
      ofertaId: String(posicao),
      varianteId: String(posicao),
      nome: `Console PlayStation 5 Slim • Oferta ${posicao}`,
      url: `https://${host}/produto/${posicao}`,
      preco: 3000 + posicao * 100,
      condicaoPreco: 'No PIX',
      imagemUrl: null,
      fonte: 'fixture',
      observadaEm: '2026-10-12T11:45:05Z',
      validaAte: '2099-10-12T12:00:05Z',
      posicao,
      pontuacao: 60 + posicao,
      explicacao: 'Oferta observada',
      pontuacaoPreco: 100,
      pontuacaoConfianca: 50,
      pontuacaoAtualizacao: 100,
      versaoProduto,
      condicaoProduto,
    };
  }

  function resultado(id: string, ofertas: readonly OfertaResultado[]): BuscaConsulta {
    return {
      id,
      status: 'Concluida',
      etapa: 'Resultado',
      parcial: false,
      motivo: null,
      codigoErro: null,
      fontesConsultadas: 3,
      fontesComSucesso: 3,
      fontesComFalha: 0,
      ofertas,
    };
  }

  it('mostra o catálogo enquanto aguarda a revisão e mantém o filtro de preço', () => {
    const inicial = oferta(1, 'Digital', 'www.amazon.com.br', 'Novo');

    const nova = { ...oferta(2, 'Com leitor', 'www.kabum.com.br', 'Novo'), preco: 2900 };

    const atualizacoes = new Subject<BuscaConsulta>();

    const acompanhar = vi.fn(() => atualizacoes);

    const obter = vi.fn(() => of({ ...resultado('busca-1', [inicial]), atualizando: true }));

    configurarResultados(obter, undefined, acompanhar);

    const fixture = TestBed.createComponent(ResultadosComponent);

    fixture.detectChanges();

    const pagina = fixture.nativeElement as HTMLElement;

    expect(pagina.textContent).toContain(inicial.nome);
    expect(pagina.textContent).toContain('Atualizando ofertas');
    expect(acompanhar).toHaveBeenCalledWith('busca-1');

    const maximo = pagina.querySelector<HTMLInputElement>('[formcontrolname="precoMaximo"]')!;

    maximo.value = '3000';
    maximo.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    atualizacoes.next(resultado('busca-1', [nova, inicial]));
    fixture.detectChanges();

    expect(pagina.textContent).toContain(nova.nome);
    expect(pagina.textContent).not.toContain(inicial.nome);
    expect(pagina.textContent).not.toContain('Atualizando ofertas');
    expect(maximo.value).toBe('3000');
    expect(obter).toHaveBeenCalledOnce();
  });

  it('combina versão, site, condição e preço sem perder a ordem das 12 ofertas', () => {
    const amazon = 'www.amazon.com.br';

    const kabum = 'www.kabum.com.br';

    const ofertas = [
      oferta(1, 'Digital', amazon, 'Novo'),
      oferta(2, 'Com leitor', kabum, 'Novo'),
      oferta(3, 'Com leitor', amazon, 'Usado'),
      oferta(4, 'Digital', 'amazon.com.br', 'Recondicionado'),
      oferta(5, null, amazon, null),
      oferta(6, 'Com leitor', kabum, null),
      oferta(7, 'Digital', amazon, 'Novo'),
      oferta(8, null, kabum, 'Usado'),
      oferta(9, 'Com leitor', amazon, 'Novo'),
      oferta(10, 'Digital', 'www.loja.example', null),
      oferta(11, 'Com leitor', 'www.loja.example', 'Recondicionado'),
      oferta(12, 'Digital', kabum, 'Novo'),
    ];

    const rota = new BehaviorSubject(convertToParamMap({ id: 'busca-1', q: 'PS5 Slim' }));

    const obter = vi.fn((id: string) =>
      of(resultado(id, id === 'busca-1' ? ofertas : [oferta(1, '128 GB', amazon, null)])),
    );

    configurarResultados(obter, rota);

    const fixture = TestBed.createComponent(ResultadosComponent);

    fixture.detectChanges();

    const pagina = fixture.nativeElement as HTMLElement;

    const titulos = () =>
      Array.from(pagina.querySelectorAll('verum-cartao-oferta h2'), (item) =>
        item.textContent.trim(),
      );

    const esperarOfertas = (...posicoes: number[]) =>
      expect(titulos()).toEqual(posicoes.map((posicao) => ofertas[posicao - 1].nome));

    const selects = () => [...pagina.querySelectorAll<HTMLSelectElement>('aside select')];

    const opcoes = (campo: number) =>
      [...selects()[campo].options].slice(1).map((opcao) => opcao.textContent.trim());

    const selecionar = (campo: number, valor: string) => {
      const select = selects()[campo];

      select.value = valor;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };

    expect(pagina.querySelector('[aria-label="Ordenar resultados"]')).toBeNull();
    esperarOfertas(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
    expect(opcoes(0)).toEqual(['Com leitor', 'Digital']);
    expect(opcoes(1)).toEqual(['Amazon', 'KaBuM!', 'loja.example']);
    expect(opcoes(2)).toEqual(['Novo', 'Recondicionado', 'Usado']);

    selecionar(0, 'Digital');
    esperarOfertas(1, 4, 7, 10, 12);
    selecionar(1, 'amazon');
    esperarOfertas(1, 4, 7);
    selecionar(2, 'Novo');
    esperarOfertas(1, 7);
    expect(pagina.textContent).toContain('Filtros (3)');

    const minimo = pagina.querySelector<HTMLInputElement>('[formcontrolname="precoMinimo"]')!;

    minimo.value = '3700';
    minimo.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    esperarOfertas(7);

    selecionar(2, 'Usado');
    esperarOfertas();
    expect(pagina.textContent).toContain('Nenhuma oferta com estes filtros');

    const limpar = [...pagina.querySelectorAll('button')].find(
      (botao) => botao.textContent.trim() === 'Limpar filtros',
    )!;

    limpar.click();
    fixture.detectChanges();
    esperarOfertas(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
    expect(obter).toHaveBeenCalledOnce();

    selecionar(0, 'Digital');
    rota.next(convertToParamMap({ id: 'busca-2', q: 'iPhone 15 128 GB' }));
    fixture.detectChanges();
    expect(selects()).toHaveLength(0);
    expect(titulos()).toHaveLength(1);
    expect(pagina.textContent).not.toContain('Filtros (1)');
  });
});

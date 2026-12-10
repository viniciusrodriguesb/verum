import { CotaBuscaComponent } from '../components/cota-busca/cota-busca';
import { NgClass } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  LucideClock,
  LucideSearch,
  LucideShieldCheck,
  LucideSlidersHorizontal,
  LucideTag,
} from '@lucide/angular';
import {
  EMPTY,
  Subject,
  catchError,
  combineLatest,
  concatWith,
  map,
  of,
  startWith,
  switchMap,
  tap,
  timer,
} from 'rxjs';
import { IniciarBuscaService } from '../services/iniciar-busca.service';

import { BuscaConsulta } from '../dtos/busca-consulta.dto';
import { BuscasService } from '../services/buscas.service';
import { mensagemErroBusca } from '../utils/mensagem-erro-busca';
import { apresentarOferta } from './mappers/oferta-apresentacao.mapper';

import { Header } from '@core/components/header/header';
import { NavegacaoMobileComponent } from '@core/components/navegacao-mobile/navegacao-mobile';

import { normalizarTermoBusca, validarTermoBusca } from '../validators/termo-busca.validator';
import { CartaoOfertaComponent } from './cartao-oferta/cartao-oferta';
import { OfertaResultado } from './models/oferta-resultado.model';

@Component({
  providers: [IniciarBuscaService],
  selector: 'verum-resultado-busca',
  standalone: true,
  imports: [
    Header,
    RouterLink,
    CotaBuscaComponent,
    NavegacaoMobileComponent,
    CartaoOfertaComponent,
    NgClass,
    ReactiveFormsModule,
    LucideClock,
    LucideSearch,
    LucideShieldCheck,
    LucideSlidersHorizontal,
    LucideTag,
  ],
  host: {
    class:
      'block min-h-dvh bg-white pb-[calc(66px+env(safe-area-inset-bottom))] text-verum-navy lg:pb-0',
  },
  templateUrl: './resultados.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResultadosComponent {
  private readonly rota = inject(ActivatedRoute);

  private readonly roteador = inject(Router);

  protected readonly inicioBusca = inject(IniciarBuscaService);

  private readonly destroyRef = inject(DestroyRef);

  private readonly inputBuscaDesktop =
    viewChild.required<ElementRef<HTMLInputElement>>('inputBuscaDesktop');

  protected readonly formularioBusca = new FormGroup({
    termo: new FormControl('', {
      nonNullable: true,
      validators: [validarTermoBusca],
    }),
  });

  protected readonly inverterFiltros = (aberto: boolean) => !aberto;

  protected readonly filtrosAbertos = signal(false);

  protected readonly formularioFiltros = new FormGroup({
    versao: new FormControl('', { nonNullable: true }),
    loja: new FormControl('', { nonNullable: true }),
    condicao: new FormControl('', { nonNullable: true }),
    precoMinimo: new FormControl<number | null>(null),
    precoMaximo: new FormControl<number | null>(null),
  });

  private readonly filtrosAtuais = toSignal(
    this.formularioFiltros.valueChanges.pipe(startWith(this.formularioFiltros.getRawValue())),
    {
      initialValue: this.formularioFiltros.getRawValue(),
    },
  );

  private readonly buscas = inject(BuscasService);

  protected readonly resultado = signal<BuscaConsulta | null>(null);

  protected readonly erro = signal<string | null>(null);

  protected get totalOfertasAnalisadas(): number {
    return this.resultado()?.ofertas.length ?? 0;
  }

  private readonly agora = toSignal(timer(0, 10000).pipe(map(() => Date.now())), {
    initialValue: Date.now(),
  });

  private readonly ofertas = computed(() =>
    (this.resultado()?.ofertas ?? []).map((oferta) => apresentarOferta(oferta, this.agora())),
  );

  protected readonly quantidadeOfertasVencidas = computed(
    () => this.ofertas().filter((oferta) => oferta.vencida).length,
  );

  protected readonly gruposFiltros = computed(() => {
    const ofertas = this.ofertas();

    return [
      {
        campo: 'versao',
        rotulo: 'Versão do produto',
        opcoes: this.opcoesFiltro(ofertas, (oferta) => oferta.versaoProduto),
      },
      {
        campo: 'loja',
        rotulo: 'Site da oferta',
        opcoes: this.opcoesFiltro(
          ofertas,
          (oferta) => oferta.loja.codigo,
          (oferta) => oferta.loja.nome,
        ),
      },
      {
        campo: 'condicao',
        rotulo: 'Condição do produto',
        opcoes: this.opcoesFiltro(ofertas, (oferta) => oferta.condicaoProduto),
      },
    ].filter((grupo) => grupo.opcoes.length > 1);
  });

  protected readonly ofertasExibidas = computed(() => {
    const { versao, loja, condicao, precoMinimo, precoMaximo } = this.filtrosAtuais();

    return this.ofertas().filter(
      (oferta) =>
        (!versao || oferta.versaoProduto === versao) &&
        (!loja || oferta.loja.codigo === loja) &&
        (!condicao || oferta.condicaoProduto === condicao) &&
        (precoMinimo == null || oferta.preco >= precoMinimo) &&
        (precoMaximo == null || oferta.preco <= precoMaximo),
    );
  });

  protected readonly quantidadeFiltrosAtivos = computed(() => {
    const { versao, loja, condicao, precoMinimo, precoMaximo } = this.filtrosAtuais();

    return [versao, loja, condicao, precoMinimo != null || precoMaximo != null].filter(Boolean)
      .length;
  });

  private readonly novaTentativa = new Subject<void>();

  protected tentarNovamente(): void {
    this.novaTentativa.next();
  }

  constructor() {
    this.observarTermoDaRota();
  }

  protected get buscaInvalida(): boolean {
    const campoTermo = this.formularioBusca.controls.termo;

    return campoTermo.invalid && campoTermo.touched;
  }

  protected get buscaBloqueada(): boolean {
    return this.inicioBusca.bloqueada(
      normalizarTermoBusca(this.formularioBusca.controls.termo.value),
    );
  }

  protected buscarNovamente(): void {
    this.formularioBusca.markAllAsTouched();

    if (this.formularioBusca.invalid) {
      this.inputBuscaDesktop().nativeElement.focus();
      return;
    }

    const termoNormalizado = normalizarTermoBusca(this.formularioBusca.controls.termo.value);

    this.inicioBusca.iniciar(termoNormalizado);
  }

  protected voltarParaBusca(): void {
    void this.roteador.navigate(['/']);
  }

  protected limparFiltros(): void {
    this.formularioFiltros.reset();
  }

  protected obterMensagemErroBusca(): string | null {
    const campoTermo = this.formularioBusca.controls.termo;

    if (campoTermo.hasError('termoObrigatorio')) {
      return 'Informe o produto que você deseja encontrar.';
    }

    if (campoTermo.hasError('termoMuitoCurto')) {
      return 'Digite pelo menos 2 caracteres para realizar a busca.';
    }

    if (campoTermo.hasError('termoMuitoLongo')) {
      return 'A pesquisa deve ter no máximo 500 caracteres.';
    }

    return null;
  }

  private observarTermoDaRota(): void {
    combineLatest([
      this.rota.queryParamMap.pipe(tap(() => this.limparFiltros())),
      this.novaTentativa.pipe(startWith(undefined)),
    ])
      .pipe(
        switchMap(([parametros]) => {
          this.resultado.set(null);
          this.erro.set(null);

          const consulta = parametros.get('q') ?? '';

          this.formularioBusca.controls.termo.setValue(consulta);

          const id = parametros.get('id');

          if (!id) {
            void this.roteador.navigate(['/']);
            return EMPTY;
          }
          return this.buscas.obter(id).pipe(
            switchMap((resultado) =>
              resultado.atualizando
                ? of(resultado).pipe(concatWith(this.buscas.acompanharAtualizacao(id)))
                : of(resultado),
            ),
            catchError((erro: unknown) => {
              this.erro.set(mensagemErroBusca(erro));
              return EMPTY;
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (resultado) => {
          if (!resultado) {
            this.resultado.update((atual) =>
              atual?.atualizando ? { ...atual, atualizando: false } : atual,
            );

            return;
          }

          if (resultado.status === 'Recebida' || resultado.status === 'Processando') {
            void this.roteador.navigate(['/busca/processamento'], {
              queryParams: { id: resultado.id, q: this.formularioBusca.controls.termo.value },
              replaceUrl: true,
            });
          } else {
            this.resultado.set(resultado);

            this.ajustarFiltrosDisponiveis();
          }
        },
      });
  }

  private ajustarFiltrosDisponiveis(): void {
    const grupos = this.gruposFiltros();

    for (const campo of ['versao', 'loja', 'condicao'] as const) {
      const controle = this.formularioFiltros.controls[campo];

      if (
        controle.value &&
        !grupos.some(
          (grupo) =>
            grupo.campo === campo && grupo.opcoes.some((opcao) => opcao.valor === controle.value),
        )
      )
        controle.reset();
    }
  }

  private opcoesFiltro(
    ofertas: readonly OfertaResultado[],
    obterValor: (oferta: OfertaResultado) => string | null,
    obterRotulo = obterValor,
  ) {
    const opcoes = new Map<string, string>();

    for (const oferta of ofertas) {
      const valor = obterValor(oferta);

      if (valor) {
        opcoes.set(valor, obterRotulo(oferta) ?? valor);
      }
    }

    return Array.from(opcoes, ([valor, rotulo]) => ({ valor, rotulo })).sort((a, b) =>
      a.rotulo.localeCompare(b.rotulo, 'pt-BR', { numeric: true }),
    );
  }
}

import { CurrencyPipe, DecimalPipe, NgClass } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import {
  LucideBadgeCheck,
  LucideClock,
  LucideExternalLink,
  LucideInfo,
  LucideShieldCheck,
  LucideSmartphone,
  LucideStar,
  LucideTag,
  LucideTruck,
} from '@lucide/angular';
import { DestaqueOferta, OfertaResultado } from '../models/oferta-resultado.model';

const ROTULOS_DESTAQUE: Readonly<Record<DestaqueOferta, string>> = {
  comum: 'Oferta correspondente',
  'melhor-escolha': 'Oferta encontrada',
  'mais-confiavel': 'Qualidade da fonte',
  'menor-preco': 'Menor preço',
};

@Component({
  selector: 'verum-cartao-oferta',
  standalone: true,
  imports: [
    CurrencyPipe,
    DecimalPipe,
    NgClass,
    LucideBadgeCheck,
    LucideClock,
    LucideExternalLink,
    LucideInfo,
    LucideShieldCheck,
    LucideSmartphone,
    LucideStar,
    LucideTag,
    LucideTruck,
  ],
  host: {
    class: 'block h-full min-w-0',
    '(document:click)': 'fecharAoClicarFora($event)',
    '(document:keydown.escape)': 'fecharDetalhes()',
  },
  templateUrl: './cartao-oferta.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CartaoOfertaComponent {
  private readonly elemento = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly oferta = input.required<OfertaResultado>();

  private readonly titulo = viewChild.required<ElementRef<HTMLElement>>('titulo');

  private readonly areaNome = viewChild.required<ElementRef<HTMLElement>>('areaNome');

  protected readonly truncado = signal(false);

  protected readonly nomeAberto = signal(false);

  private nomeFixado = false;

  protected readonly rotuloLoja = computed(() =>
    this.oferta().loja.codigo === 'amazon' ? 'Ver na Amazon' : 'Ver na loja',
  );

  protected readonly atributos = computed(() => {
    const nome = this.oferta().produto;

    if (!/\b(?:playstation\s*5|ps5)\b/i.test(nome) || !/\bconsole\b/i.test(nome)) return '';

    const edicao = /\b(?:com leitor|com disco)\b/i.test(nome)
      ? 'Com leitor'
      : /\b(?:edição digital|digital edition|sem leitor|sem disco)\b/i.test(nome)
        ? 'Digital'
        : '';

    const capacidade = nome.match(/\b(825|[12])\s*(GB|TB)\b/i);

    const armazenamento = capacidade ? capacidade[1] + ' ' + capacidade[2].toUpperCase() : '';

    const regiao = nome.match(/\b(?:região|versão)\s+(japonesa|americana|europeia|brasileira)\b/i);

    return [edicao, armazenamento, regiao?.[0]].filter(Boolean).join(' · ');
  });

  constructor() {
    afterRenderEffect((limpar) => {
      this.oferta();

      const titulo = this.titulo().nativeElement;

      const medir = () => this.truncado.set(titulo.scrollHeight > titulo.clientHeight);

      medir();
      if (typeof ResizeObserver === 'undefined') return;

      const observador = new ResizeObserver(medir);

      observador.observe(titulo);
      limpar(() => observador.disconnect());
    });
  }

  protected mostrarNomeAoPassar(evento: PointerEvent): void {
    if (evento.pointerType === 'mouse') this.mostrarNome();
  }

  protected mostrarNome(): void {
    this.nomeAberto.set(true);
  }

  protected ocultarNome(): void {
    if (!this.nomeFixado) this.nomeAberto.set(false);
  }

  protected alternarNome(): void {
    if (this.nomeFixado) {
      this.fecharNome();
    } else {
      this.nomeFixado = true;
      this.mostrarNome();
    }
  }

  protected fecharNome(): void {
    this.nomeFixado = false;
    this.nomeAberto.set(false);
  }

  protected fecharDetalhes(): void {
    this.fecharNome();
    this.fecharExplicacao();
  }

  protected readonly explicacaoAberta = signal(false);

  protected readonly rotuloDestaque = computed(() => ROTULOS_DESTAQUE[this.oferta().destaque]);

  protected fecharAoClicarFora(evento: MouseEvent): void {
    const alvo = evento.target as Node;

    if (this.nomeAberto() && !this.areaNome().nativeElement.contains(alvo)) this.fecharNome();
    if (this.explicacaoAberta() && !this.elemento.nativeElement.contains(alvo))
      this.fecharExplicacao();
  }

  protected fecharExplicacao(): void {
    this.explicacaoAberta.set(false);
  }

  protected alternarExplicacao(): void {
    this.explicacaoAberta.update((aberta) => !aberta);
  }
}

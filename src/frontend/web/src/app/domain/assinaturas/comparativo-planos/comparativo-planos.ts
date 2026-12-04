import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { nomePlano } from '@domain/conta/utils/plano-apresentacao';
import { firstValueFrom } from 'rxjs';
import { PlanoComparativo } from '../dtos/plano-comparativo.dto';
import { AssinaturasService } from '../services/assinaturas.service';

@Component({
  selector: 'verum-comparativo-planos',
  imports: [CurrencyPipe],
  templateUrl: './comparativo-planos.html',
  styleUrl: './comparativo-planos.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ComparativoPlanosComponent implements OnInit {
  protected readonly autenticacao = inject(AutenticacaoService);

  private readonly api = inject(AssinaturasService);

  private readonly roteador = inject(Router);

  protected readonly planos = signal<readonly PlanoComparativo[]>([]);

  protected readonly carregando = signal(true);

  protected readonly erro = signal(false);

  protected readonly nomePlano = (codigo: string) =>
    codigo === 'VISITANTE' ? 'Visitante' : nomePlano(codigo);

  protected contratarDisponivel(plano: PlanoComparativo): boolean {
    return (
      plano.codigo === 'VISITANTE' ||
      plano.codigo === 'FREE' ||
      (plano.codigo !== 'VERUM_PLUS' && plano.contratacaoDisponivel && plano.valorMensal !== null)
    );
  }

  ngOnInit(): void {
    void this.carregar();
  }

  protected async carregar(): Promise<void> {
    this.carregando.set(true);
    this.erro.set(false);
    try {
      const ordem = ['VISITANTE', 'FREE', 'BUSCA_PLUS', 'VERUM_PLUS'];

      const planos = await firstValueFrom(this.api.compararPlanos());

      this.planos.set(
        [...planos].sort((a, b) => ordem.indexOf(a.codigo) - ordem.indexOf(b.codigo)),
      );
    } catch {
      this.erro.set(true);
    } finally {
      this.carregando.set(false);
    }
  }

  protected descricao(codigo: string): string {
    return (
      {
        VISITANTE: 'Experimente a busca, sem criar uma conta.',
        FREE: 'Seu ponto de partida para comparar com mais frequência.',
        BUSCA_PLUS: 'Mais buscas para pesquisar suas próximas compras.',
        VERUM_PLUS: 'Mais buscas. Radar em preparação.',
      }[codigo] ?? ''
    );
  }

  protected async escolher(plano: PlanoComparativo): Promise<void> {
    if (plano.codigo === 'VISITANTE') {
      const busca = document.getElementById('formulario-busca');

      busca?.scrollIntoView({ block: 'center', behavior: 'instant' });
      busca?.querySelector('input')?.focus();
    } else if (plano.codigo === 'FREE' && !this.autenticacao.autenticado()) {
      await this.autenticacao.cadastrar();
    } else if (this.autenticacao.autenticado()) {
      await this.roteador.navigate(['/conta'], { fragment: 'plano' });
    } else if (plano.contratacaoDisponivel) {
      await this.autenticacao.entrar(location.origin + '/conta#plano');
    }
  }
}

import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { LucideMenu, LucideX } from '@lucide/angular';
import { filter } from 'rxjs';

interface ItemMenu {
  readonly rotulo: string;
  readonly rota: string;
  readonly fragmento?: string;
  readonly somenteDesktop?: boolean;
}

@Component({
  selector: 'verum-header',
  standalone: true,
  imports: [RouterLink, LucideMenu, LucideX],
  templateUrl: './header.html',
  styleUrl: './header.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown.escape)': 'dispensarMenu($event)',
  },
})
export class Header {
  protected readonly autenticacao = inject(AutenticacaoService);

  readonly buscaCompacta = input(false);

  protected readonly menuAberto = signal(false);

  private readonly botaoMenu = viewChild.required<ElementRef<HTMLButtonElement>>('botaoMenu');

  protected readonly itensMenu: readonly ItemMenu[] = [
    {
      rotulo: 'Buscar preços',
      rota: '/',
      somenteDesktop: true,
    },
    {
      rotulo: 'Planos',
      rota: '/',
      fragmento: 'planos',
    },
    {
      rotulo: 'Verum Radar',
      rota: '/radar',
      somenteDesktop: true,
    },
    {
      rotulo: 'Como funciona',
      rota: '/',
      fragmento: 'como-funciona',
    },
  ];

  constructor() {
    inject(Router)
      .events.pipe(
        filter((evento) => evento instanceof NavigationEnd || evento instanceof NavigationSkipped),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.fecharMenu());
  }

  protected alternarMenu(): void {
    if (this.menuAberto()) {
      this.fecharMenu(true);
      return;
    }

    this.menuAberto.set(true);
  }

  protected dispensarMenu(evento: Event): void {
    if (!this.menuAberto() || evento.defaultPrevented) return;

    evento.preventDefault();
    this.fecharMenu(true);
  }

  protected fecharMenu(restaurarFoco = false): void {
    if (!this.menuAberto()) return;

    this.menuAberto.set(false);

    if (restaurarFoco) this.botaoMenu().nativeElement.focus({ preventScroll: true });
  }
}

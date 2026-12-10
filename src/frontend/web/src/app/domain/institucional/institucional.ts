import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Header } from '@core/components/header/header';
import { NavegacaoMobileComponent } from '@core/components/navegacao-mobile/navegacao-mobile';
import { RodapeComponent } from '@core/components/rodape/rodape';
import {
  LucideArrowLeft,
  LucideCircleHelp,
  LucideClock,
  LucideFileText,
  LucideLockKeyhole,
  LucideSearchCheck,
  LucideShieldCheck,
  LucideTag,
} from '@lucide/angular';

@Component({
  selector: 'verum-institucional',
  imports: [
    Header,
    NavegacaoMobileComponent,
    RodapeComponent,
    RouterLink,
    LucideArrowLeft,
    LucideCircleHelp,
    LucideClock,
    LucideFileText,
    LucideLockKeyhole,
    LucideSearchCheck,
    LucideShieldCheck,
    LucideTag,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './institucional.html',
  styleUrl: './institucional.scss',
})
export class InstitucionalComponent {
  private readonly rota = inject(ActivatedRoute);

  protected readonly pagina = this.rota.snapshot.data['pagina'];

  protected readonly titulo = this.rota.snapshot.data['titulo'];

  private readonly parametros = toSignal(this.rota.queryParamMap, { requireSync: true });

  protected readonly buscaAnterior = computed(() => {
    const parametros = this.parametros();

    const id = parametros.get('id');

    return id ? { id, q: parametros.get('q') } : null;
  });
}

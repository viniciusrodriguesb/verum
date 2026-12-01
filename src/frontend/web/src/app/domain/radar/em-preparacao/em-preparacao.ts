import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Header } from '@core/components/header/header';
import { NavegacaoMobileComponent } from '@core/components/navegacao-mobile/navegacao-mobile';
import { IlustracaoRadarComponent } from '@shared/components/ilustracao-radar/ilustracao-radar';

@Component({
  selector: 'verum-radar-em-preparacao',
  imports: [RouterLink, Header, NavegacaoMobileComponent, IlustracaoRadarComponent],
  templateUrl: './em-preparacao.html',
  styleUrl: './em-preparacao.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RadarEmPreparacaoComponent {}

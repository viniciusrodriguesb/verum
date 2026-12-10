import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'verum-rodape',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './rodape.html',
})
export class RodapeComponent {
  protected readonly ano = new Date().getFullYear();
}

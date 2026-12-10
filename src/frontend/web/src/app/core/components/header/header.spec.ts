import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { Header } from './header';

describe('Header', () => {
  let fixture: ComponentFixture<Header>;

  const autenticado = signal(false);

  beforeEach(async () => {
    autenticado.set(false);

    await TestBed.configureTestingModule({
      providers: [{ provide: AutenticacaoService, useValue: { autenticado } }, provideRouter([])],
      imports: [Header],
    }).compileComponents();

    fixture = TestBed.createComponent(Header);
    await fixture.whenStable();
  });

  it('mostra as ações adequadas à sessão no mesmo painel de navegação', () => {
    const painel = (fixture.nativeElement as HTMLElement).querySelector('#menu-cabecalho')!;

    expect(painel.textContent).toContain('Entrar');
    expect(painel.textContent).toContain('Criar conta');

    autenticado.set(true);
    fixture.detectChanges();

    expect(painel.textContent).toContain('Minha conta');
    expect(painel.textContent).toContain('Sair');
    expect(painel.textContent).not.toContain('Criar conta');
  });

  it('anuncia o estado do menu e restaura o foco ao pressionar Escape', () => {
    const header = fixture.nativeElement as HTMLElement;

    const menu = header.querySelector<HTMLButtonElement>('.botao-menu')!;

    menu.click();
    fixture.detectChanges();

    expect(menu.getAttribute('aria-expanded')).toBe('true');

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', cancelable: true }));
    fixture.detectChanges();

    expect(menu.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(menu);
  });
});

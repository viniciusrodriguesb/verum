import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AutenticacaoService } from '@core/autenticacao/services/autenticacao.service';
import { NavegacaoMobileComponent } from './navegacao-mobile';

describe('NavegacaoMobileComponent', () => {
  let component: NavegacaoMobileComponent;

  let fixture: ComponentFixture<NavegacaoMobileComponent>;

  const autenticado = signal(false);

  beforeEach(async () => {
    autenticado.set(false);

    await TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AutenticacaoService, useValue: { autenticado } }],
      imports: [NavegacaoMobileComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(NavegacaoMobileComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('oferece destinos distintos sem histórico desabilitado ou redirecionamento redundante', () => {
    fixture.detectChanges();

    const links = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a'));

    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/', '/radar', '/conta']);
    expect(links.map((link) => link.textContent.trim())).toEqual(['Buscar', 'Radar', 'Entrar']);

    expect(links.some((link) => link.hasAttribute('aria-disabled'))).toBe(false);

    autenticado.set(true);
    fixture.detectChanges();

    expect(links.map((link) => link.textContent.trim())).toEqual(['Buscar', 'Radar', 'Conta']);
  });
});

using Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Configuracoes;

namespace Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Provedores;

internal static class NagemProvider
{
  public const string Nome = "nagem";

  private const string Cartao = "a[href^='/produto/detalhes/'][title]:has(.buscaProd_RetornoBusca)";

  private const string BuscaVazia = ":text-is('Nenhum produto encontrado nesta busca.')";

  private const string ValorTotal = @"^R\$\s*[\d.,]+(?=\s|$)";

  public static LojaPlaywrightOptions CriarConfiguracao() => new()
  {
    UrlBusca = "https://www.nagem.com.br/navegacao?busca={consulta}",

    HostsPermitidos = ["www.nagem.com.br", "static.nagem.com.br"],

    ResultadosProntos = Cartao + ":visible, " + BuscaVazia + ":visible",

    Itens = Cartao,

    SemResultados = BuscaVazia,

    MaxPaginas = 1,

    MaxItens = 48,

    Campos = new()
    {
      ["nome"] = new() { Atributo = "title", Obrigatorio = true },

      ["preco"] = new() { Seletor = ".precoPOR", PadraoExtracao = ValorTotal, Obrigatorio = true },

      ["precoPix"] = new() { Seletor = ".precoPOR:has-text('no PIX')", PadraoExtracao = ValorTotal },

      ["imagem"] = new() { Seletor = "img.img-search", Atributo = "src" }
    }
  };
}

using Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Configuracoes;

namespace Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Provedores;

internal static class MadeiraMadeiraProvider
{
  public const string Nome = "madeiramadeira";

  private const string Cartao = "a[data-testid='general-container-product_card'][href]";

  private const string PrecoAtual = "[data-testid='general-text-product_card_price_to']";

  private const string BuscaVazia = "main :text-is('Nenhum produto encontrado')";

  public static LojaPlaywrightOptions CriarConfiguracao() => new()
  {
    UrlBusca = "https://www.madeiramadeira.com.br/busca/{consulta}",

    HostsPermitidos = ["www.madeiramadeira.com.br", "product-hub-prd.madeiramadeira.com.br"],

    ResultadosProntos = Cartao + ":visible, " + BuscaVazia + ":visible",

    Itens = Cartao,

    SemResultados = BuscaVazia,

    MaxPaginas = 1,

    MaxItens = 48,

    Campos = new()
    {
      ["nome"] = new() { Seletor = "[data-testid='general-text-product_card_name']", Obrigatorio = true },

      ["preco"] = new() { Seletor = PrecoAtual, Obrigatorio = true },

      ["imagem"] = new() { Seletor = "img[data-testid='general-image-product_card_image'] >> nth=0", Atributo = "src" }
    }
  };
}

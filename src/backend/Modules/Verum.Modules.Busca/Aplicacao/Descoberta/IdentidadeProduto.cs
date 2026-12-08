using System.Text.RegularExpressions;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class IdentidadeProduto
{
  private const string TipoAcessorio = @"\b(?:acessorios?|adaptadores?|hubs?|capas?|capinhas?|pel[i\uFFFD]culas?|suportes?|antenas?|conversor(?:es)?|receptor(?:es)?|carregador(?:es)?|cabos?|docks?|"
    + @"(?:bases?|estacao|estacoes)\s+(?:de\s+)?carregamento|fitas?\s+antiderrapantes?)\b";

  private const string TipoPeca = @"\b(?:pecas?\s+(?:de\s+)?reposicao|reposicao|tela\s+(?:lcd|display)|display\s+para)\b";

  private static readonly Regex TipoItem = new($"{TipoAcessorio}|{TipoPeca}", RegexOptions.Compiled);

  private static readonly Regex AlvoDeCompatibilidade = new(@"\b(?:compativel|compativeis|compatible)\s+(?:com|with)\b", RegexOptions.Compiled);

  private const string SinalRecipiente = @"\b(?:potes?|tigelas?|petisqueiras?|barcas?\s+servir|tabuas?|tintas?|caixas?\s+termicas?)\b";

  private static readonly (string Pedido, string Titulo, string? ExcecaoNoPedido)[] RestricoesDeTipo =
  [
    (@"\bacai\b", SinalRecipiente, SinalRecipiente),
    (@"\blego\b", @"\b(?:livro|guia|manual|instructions|handbook|step-by-step)\b", @"\b(?:livro|guia|manual)\b"),
    (@"\bkit\s+\d+\s+shampoos?\b", @"\b(?:condicionador|mascara|leave-in)\b", null)
  ];

  private static readonly (string Nome, string Sinal)[] Categorias =
  [
    ("celular", @"\b(?:smartphones?|celulares?|iphone\s*\d*|moto\s*g\d+|redmi|galaxy\s+[as]\d+)\b"),
    ("notebook", @"\b(?:notebooks?|laptops?|macbook|inspiron)\b"),
    ("mouse", @"\b(?:mouse|mouses|mx\s+master)\b"),
    ("streaming", @"\b(?:streaming\s+(?:sticks?|players?)|roku\s+(?:express|streaming)|chromecast|fire\s+tv\s+stick|tv\s+(?:box|stick|dongle))\b"),
    ("tv", @"\b(?:tvs?|televisores?)\b"),
    ("console", @"\b(?:consoles?|playstation\s*5|xbox|nintendo\s+switch)\b"),
    ("controle", @"^controles?\b|\b(?:dualsense|joysticks?|gamepads?|controles?\s+(?:sem\s+fio|para\s+video\s*game))\b"),
    ("livro", @"\b(?:livros?|books?|isbn)\b"),
    ("utensilio", @"\b(?:colher(?:es)?|espatulas?|tigelas?|cumbucas?)\b"),
    ("alimento", @"\b(?:alimentos?|mercearia|sorvetes?|polpas?|acai)\b"),
    ("movel", @"\b(?:moveis|mesa\s+de\s+centro|mesas|estantes|armarios|balcao|balcoes|gaveteiros?|rack\s+para)\b"),
  ];

  private static readonly (string Nome, Regex Sinal)[] Classificadores = Categorias
    .Select(x => (x.Nome, new Regex(x.Sinal, RegexOptions.Compiled))).ToArray();

  public static bool ItemIncompativel(string pedido, string titulo, string categoria = "")
  {
    var solicitado = ClassificarCategoria(pedido);

    if (solicitado is null || TipoExplicito(pedido) >= 0) return false;

    var folha = categoria.Split('>', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
      .LastOrDefault() ?? "";

    var (informado, indiceCategoria) = Classificar(folha);

    var tipoTitulo = TipoExplicito(titulo);

    var (inferido, primeiroProduto) = Classificar(titulo);

    var tipoCategoria = TipoExplicito(folha);

    var compatibilidade = AlvoDeCompatibilidade.Match(titulo);

    return tipoCategoria >= 0 && tipoCategoria < indiceCategoria
      || informado is not null && informado != solicitado
      || tipoTitulo >= 0 && tipoTitulo < primeiroProduto
      || compatibilidade.Success && inferido == solicitado && compatibilidade.Index < primeiroProduto && informado != solicitado
      || inferido is not null && inferido != solicitado;
  }

  private static int TipoExplicito(string texto)
  {
    var sinal = TipoItem.Match(texto);

    return sinal.Success ? sinal.Index : -1;
  }

  private static string? ClassificarCategoria(string texto) => Classificar(texto).Nome;

  private static (string? Nome, int Indice) Classificar(string texto)
  {
    (string? Nome, int Indice) resultado = (null, int.MaxValue);

    foreach (var (nome, sinal) in Classificadores)
    {
      var acerto = sinal.Match(texto);

      if (acerto.Success && acerto.Index < resultado.Indice)
        resultado = (nome, acerto.Index);
    }

    return resultado;
  }

  public static bool EdicaoIncompativel(string pedido, string titulo, string? idioma = null)
  {
    const string derivado = @"\b(?:resumos?|cadernos?\s+de\s+atividades|guias?\s+de\s+leitura)\b";

    var pedidoNormalizado = NormalizacaoOferta.Normalizar(pedido);

    var tituloNormalizado = NormalizacaoOferta.Normalizar(titulo);

    if (Regex.IsMatch(tituloNormalizado, derivado)
      && !Regex.IsMatch(pedidoNormalizado, @"\b(?:resumos?|cadernos?|guias?)\b")) return true;

    var idiomaPedido = IdiomaExplicito(pedidoNormalizado);

    var idiomaAnuncio = IdiomaExplicito(tituloNormalizado)
      ?? IdiomaDoAnuncio(idioma) ?? IdiomaSubtitulo(titulo);

    if (idiomaAnuncio is null) return false;

    return idiomaPedido is not null ? idiomaPedido != idiomaAnuncio
      : idiomaAnuncio != "pt" && Regex.IsMatch(pedido, "[ãõâêôç]", RegexOptions.IgnoreCase);
  }

  private static string? IdiomaExplicito(string texto) => Regex.Match(texto,
    @"\b(?:edicao\s+(?:em\s+)?|idioma\s*:?\s+|livro\s+em\s+|versao\s+em\s+)(portugues|espanhol|ingles)\b").Groups[1].Value switch
    {
      "portugues" => "pt",
      "espanhol" => "es",
      "ingles" => "en",
      _ => null
    };

  private static string? IdiomaDoAnuncio(string? idioma) => idioma?.Trim().ToLowerInvariant().Split('-', '_')[0] switch
  {
    "pt" or "portuguese" or "português" => "pt",
    "es" or "spanish" or "español" => "es",
    "en" or "english" => "en",
    _ => null
  };

  private static string? IdiomaSubtitulo(string titulo)
  {
    var separador = titulo.IndexOf(':');

    if (separador < 0) return null;

    var subtitulo = titulo[(separador + 1)..];

    return Regex.IsMatch(subtitulo, @"\b(?:pequeñ[oa]s?|años?|enseñanzas?|sueñ[oa]s?|diseñ[oa]s?)\b",
      RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ? "es" : null;
  }

  public static bool KitNaoSolicitado(string pedido, string titulo) =>
    Regex.IsMatch(titulo, @"^\s*(?:kit|combo|box)\b", RegexOptions.IgnoreCase) && titulo.Contains('+')
    && !Regex.IsMatch(pedido, @"\b(?:kit|combo|box|pack)\b", RegexOptions.IgnoreCase);

  public static bool CondicaoIncompativel(string pedido, string titulo)
  {
    const string usado = @"\b(?:seminov[oa]s?|usad[oa]s?|recondicionad[oa]s?|refurbished|open box|vitrine)\b";

    const string importado = @"\b(?:importad[oa]s?|compra internacional|envio internacional)\b";

    return Regex.IsMatch(titulo, usado) && !Regex.IsMatch(pedido, usado)
      || Regex.IsMatch(titulo, importado) && !Regex.IsMatch(pedido, importado);
  }

  public static bool CompatibilidadeValida(string pedido, string titulo)
  {
    const string informatica = @"\b(?:macbook|notebook|iphone|galaxy|moto\s*g\d+|redmi|poco)\b";

    const string peca = @"^(?:telas?)\b|\b(?:mouse|teclados?|peliculas?|tela\s+(?:lcd|display|para)|display|flex|baterias?|antenas?|analogic[oa]s?|reparo|reposicao|cumbucas?|cremeiras?|"
      + @"protetor(?:es)?\s+de\s+tela|conversor(?:es)?\s+digital|suportes?\s+(?:bases?\s+)?(?:de|para)\s+celular)\b";

    var componente = Regex.Match(titulo, peca);

    var aparelho = Regex.Match(titulo, informatica);

    if (Regex.IsMatch(pedido, informatica) && componente.Success && (!aparelho.Success || componente.Index < aparelho.Index)
      && !Regex.IsMatch(pedido, peca)) return false;

    if (Regex.IsMatch(pedido, @"\b(?:dualsense|tv|acai)\b") && componente.Success
      && !Regex.IsMatch(pedido, peca)) return false;

    return !RestricoesDeTipo.Any(regra => Regex.IsMatch(pedido, regra.Pedido) && Regex.IsMatch(titulo, regra.Titulo)
      && (regra.ExcecaoNoPedido is null || !Regex.IsMatch(pedido, regra.ExcecaoNoPedido)));
  }
}

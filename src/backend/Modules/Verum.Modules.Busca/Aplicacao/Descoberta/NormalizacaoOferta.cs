using System.Text;
using System.Text.RegularExpressions;
using Verum.Modules.Busca.Contratos.InteligenciaArtificial.DTOs;
using Verum.Modules.Ofertas.Contratos.Descoberta;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class NormalizacaoOferta
{
  public static string CorrigirGrafia(string consulta) =>
    Regex.Replace(consulta, @"\bgalaxi(?=\s+[as]\d+\b)", "galaxy", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

  public static string Normalizar(string texto)
  {
    var semAcentos = Regex.Replace(texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD), @"\p{Mn}", "")
      .Normalize(NormalizationForm.FormC);

    var modeloNormalizado = Regex.Replace(CorrigirGrafia(semAcentos), @"\bps\s*5\b", "playstation 5");

    var televisao = Regex.Replace(modeloNormalizado, @"\b(televisao|televisor|televisores)\b", "tv");

    if (Regex.IsMatch(televisao, @"\btv\b"))
      televisao = Regex.Replace(televisao, @"\buhd\b", "4k");

    return televisao;
  }

  private static string[] Tokens(string texto)
  {
    var modelosUnificados = Regex.Replace(Normalizar(texto), @"\b(playstation|iphone)\s*(\d{1,2})\b", "$1$2");

    var medidasPneu = Regex.Replace(modelosUnificados, @"\b(\d{3})\s*/\s*(\d{2})\s*r\s*(\d{2})\b", "$1/$2 r$3");

    var capacidadesUnificadas = Regex.Replace(medidasPneu,
      @"\b(\d+)\s+(tb|gb|mb|mhz|ghz|hz|mm|cm|ml|kg|g|w|v|k)\b", "$1$2");

    return Regex.Matches(capacidadesUnificadas, @"[a-z0-9]+").Select(x => x.Value).ToArray();
  }

  private static string[] TermosConsulta(string consulta) => Tokens(consulta)
    .Where(x => x is not ("o" or "a" or "os" or "as" or "de" or "da" or "do" or "das" or "dos" or "e" or "um" or "uma")
      && (x != "smart" || !Regex.IsMatch(Normalizar(consulta), @"\btv\b")))
    .Distinct().ToArray();

  public static bool ConsultaEspecifica(string consulta)
  {
    var termos = TermosConsulta(consulta);

    return termos.Length >= 2 || termos.Any(x => x is "tv" or "pc" || x.Length >= 3 && x.Any(char.IsAsciiLetterLower));
  }

  public static bool Corresponde(string consulta, string nome) => Correspondencia(consulta, nome) >= 0;

  internal static int Correspondencia(string consulta, string nome)
  {
    var tokens = TermosConsulta(consulta);

    var titulo = Tokens(nome).ToHashSet();

    foreach (var familia in new[] { "iphone", "playstation" })
      if (tokens.Contains(familia) && titulo.Any(x => Regex.IsMatch(x, $@"^{familia}\d{{1,2}}$")))
        titulo.Add(familia);

    var faltantes = tokens.Where(x => !titulo.Contains(x)).ToArray();

    if (tokens.Length == 0 || faltantes.Length > 1) return -1;

    if (faltantes.Length == 0) return 0;

    // Uma palavra longa pode ter erro de digitação. Números e modelos permanecem exatos.
    return titulo.Except(tokens).Any(x => PalavraProxima(faltantes[0], x)) ? 1 : -1;
  }

  private static bool PalavraProxima(string consulta, string titulo)
  {
    if (Math.Min(consulta.Length, titulo.Length) < 6 || Math.Max(consulta.Length, titulo.Length) > 64
      || Math.Abs(consulta.Length - titulo.Length) > 1
      || !consulta.All(char.IsAsciiLetterLower) || !titulo.All(char.IsAsciiLetterLower)) return false;

    var indice = 0;

    while (indice < Math.Min(consulta.Length, titulo.Length) && consulta[indice] == titulo[indice]) indice++;

    if (indice == Math.Min(consulta.Length, titulo.Length)) return true;

    if (consulta.Length != titulo.Length)
      return consulta.Length > titulo.Length
        ? consulta.AsSpan(indice + 1).SequenceEqual(titulo.AsSpan(indice))
        : consulta.AsSpan(indice).SequenceEqual(titulo.AsSpan(indice + 1));

    if (consulta.AsSpan(indice + 1).SequenceEqual(titulo.AsSpan(indice + 1))) return true;

    return indice + 1 < consulta.Length && consulta[indice] == titulo[indice + 1] && consulta[indice + 1] == titulo[indice]
      && consulta.AsSpan(indice + 2).SequenceEqual(titulo.AsSpan(indice + 2));
  }

  public static decimal Relevancia(string consulta, string nome)
  {
    if (!Corresponde(consulta, nome)) return 0m;

    const string acessorios = @"\b(capas?|capinhas?|peliculas?|controles?|controllers?|dualsense|suportes?|cabos?|adaptadores?|case|carregador|fone|caneta|protetor|grampos?|refil|lonas?|bolsas?|"
      + @"botoes|botao|sacos?|mandril|mandris|selos?|valvulas?|pinos?|pesos?|filtros?|raqueteiras?|headsets?|jogos?|portal|borrachas?|rodinhas?|bocal|bocais|bicos?|escovas?|pecas?|acessorios?|reposicao|"
      + @"caixas?(?=\s+(?:para|de)\s+oculos)|pen\s*drive|pendrive|cartao\s+de\s+memoria|modulos?\s+de\s+memoria|stand|bases?|disc\s+drive|disk\s+drive|coolers?|ventoinhas?|tampas?|"
      + @"leitor(?:es)?(?!\s+digit(?:al|ais)\b)(?:\s+(?:de\s+)?disco)?|unidade\s+de\s+disco|drive\s+de\s+disco|fontes?(?:\s+(?:de\s+)?alimentacao)?)\b";

    var titulo = Normalizar(nome);

    var pedido = Normalizar(consulta);

    if (IdentidadeProduto.ItemIncompativel(pedido, titulo) || !IdentidadeProduto.CompatibilidadeValida(pedido, titulo)
      || IdentidadeProduto.EdicaoIncompativel(consulta, nome)) return 0m;

    // Compatibilidade não prova identidade. Não mistura condição ou edição não solicitada.
    if (Regex.IsMatch(pedido, @"\b(iphone|smartphone|celular)\b")
      && Regex.IsMatch(titulo, @"\b(pen\s*drive|pendrive|capinha|pelicula|capa|adaptador)\b")
      && !Regex.IsMatch(pedido, @"\b(pen\s*drive|pendrive|capinha|pelicula|capa|adaptador)\b")) return 0m;

    if (IdentidadeProduto.CondicaoIncompativel(pedido, titulo)) return 0m;

    if (Regex.IsMatch(pedido, @"\b(?:iphone\s*\d{1,2}|s\d{2})\b")
      && new[] { "pro", "plus", "max", "mini", "ultra", "fe", "air" }.Any(x => Regex.IsMatch(titulo, $@"\b{x}\b")
        && !Regex.IsMatch(pedido, $@"\b{x}\b"))) return 0m;

    var acessorio = Regex.Match(titulo, acessorios);

    const string produtosPrincipais = @"\b(smartphone|celular|console|tv|grampeador|torneira|barraca|bola|caderno|papel|livro|aspirador|furadeira|panela|cafeteira|air\s*fryer|oculos|raquete|halter|monitor|notebook|ssd|ventilador)\b";

    var principal = Regex.Match(titulo, produtosPrincipais);

    var tipoPedido = Regex.Match(pedido, produtosPrincipais);

    var compatibilidade = Regex.Match(titulo, @"\b(para|for|compativel|compativeis)\b");

    if (tipoPedido.Index == 0 && tipoPedido.Value is "ssd" or "notebook"
      && principal.Success && principal.Value != tipoPedido.Value && !Regex.IsMatch(pedido, acessorios)) return 0m;

    if (tipoPedido.Success && tipoPedido.Index == 0 && principal.Success && compatibilidade.Success
      && compatibilidade.Index < principal.Index && !Regex.IsMatch(pedido, acessorios)) return 0m;

    // Marcas podem preceder o acessório. Um produto principal identificado antes dele preserva kits de console/celular.
    var acessorioNaoSolicitado = acessorio.Success && (!principal.Success || acessorio.Index < principal.Index);

    if (acessorioNaoSolicitado && !Regex.IsMatch(pedido, acessorios)) return 30m;

    const string conteudoDigital = @"\b(?:e-?books?|edicao\s+kindle|kindle\s+unlimited|assinatura|manua(?:l|is)|guias?|guides?|handbooks?)\b";

    var dispositivoKindle = TermosConsulta(pedido).Take(3).Any(x => x == "kindle" || PalavraProxima(x, "kindle"))
      && !Regex.IsMatch(pedido, acessorios + "|" + conteudoDigital + @"|\blivros?\b");

    if (dispositivoKindle && (!Regex.IsMatch(titulo, @"^(?:(?:novo|amazon|leitor\s+digital)\s+)*kindle\b")
      || Regex.IsMatch(titulo, conteudoDigital))) return 0m;

    if (Regex.IsMatch(pedido, @"\bplaystation\s*5\b") && !Regex.IsMatch(pedido, acessorios)
      && !Regex.IsMatch(titulo, @"\bconsole\b|^(?:sony\s+)?playstation\s*5\b")) return 0m;

    return 100m - Math.Min(20, Math.Max(0, Tokens(nome).Length - Tokens(consulta).Length));
  }

  public static string? UrlCanonica(string? valor)
  {
    if (!Uri.TryCreate(valor, UriKind.Absolute, out var uri) || uri.Scheme != "https"
      || uri.HostNameType != UriHostNameType.Dns || !uri.Host.Contains('.') || uri.IsLoopback
      || valor!.Length > 8192 || !string.IsNullOrEmpty(uri.UserInfo)) return null;

    return new UriBuilder(uri) { Fragment = "" }.Uri.AbsoluteUri;
  }

  public static OfertaDescoberta? DaLoja(ItemConsultaLoja item, string fonte, string consulta, DateTimeOffset observadaEm)
  {
    item.Campos.TryGetValue("nome", out var nome);

    item.Campos.TryGetValue("precoPix", out var texto);

    var pix = !string.IsNullOrWhiteSpace(texto);

    if (!pix) item.Campos.TryGetValue("preco", out texto);

    item.Campos.TryGetValue("imagem", out var imagem);

    item.Campos.TryGetValue("disponivel", out var disponibilidade);

    item.Campos.TryGetValue("condicao", out var condicao);

    item.Campos.TryGetValue("vendedor", out var vendedor);

    var url = UrlCanonica(item.Url);

    if (disponibilidade == "false" || IdentidadeProduto.CondicaoIncompativel(Normalizar(consulta), Normalizar(condicao ?? ""))
      || url is null || string.IsNullOrWhiteSpace(nome) || nome.Length > 300 || Relevancia(consulta, nome) <= 30m
      || !NormalizacaoPreco.Tentar(texto, out var preco)
      || preco <= 0 || preco > 9999999999.99m) return null;

    return new(nome, url, preco, pix ? "À vista no PIX; confirme as condições na loja." : "Preço anunciado; confirme vendedor e condições na loja.",
      UrlCanonica(imagem), fonte, false, pix ? "Preço PIX observado no card público da loja." : "Preço total anunciado no card público da loja.", observadaEm,
      Disponivel: disponibilidade == "true" ? true : null, Condicao: condicao, Vendedor: vendedor);
  }

  public static OfertaDescoberta? DaIa(ProdutoCandidatoIa item, string consulta, DateTimeOffset observadaEm)
  {
    var url = UrlCanonica(item.Url);

    var preco = item.PrecoPix ?? item.Preco;

    if (url is null || item.Nome.Length > 300 || Relevancia(consulta, item.Nome) <= 30m
      || preco is null or <= 0 or > 9999999999.99m || decimal.Round(preco.Value, 2) != preco.Value
      || item.Moeda != "BRL" || item.Disponibilidade != "disponivel"
      || item.CondicaoProduto != "novo" || item.Correspondencia != "exata"
      || item.CondicaoPreco?.Length > 300 || string.IsNullOrWhiteSpace(item.Evidencia)) return null;

    return new(item.Nome, url, preco.Value,
      item.PrecoPix.HasValue ? "À vista no PIX; confirme na loja." : item.CondicaoPreco ?? "Preço informado pela fonte; confirme na loja.",
      UrlCanonica(item.ImagemUrl), "ia", true, item.Evidencia, observadaEm);
  }
}

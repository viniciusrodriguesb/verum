using System.Text.RegularExpressions;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class IdentidadeProduto
{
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

    const string recipiente = @"\b(?:potes?|tigelas?|petisqueiras?|barcas?\s+servir|tabuas?|tintas?|caixas?\s+termicas?)\b";

    if (Regex.IsMatch(pedido, @"\bacai\b") && Regex.IsMatch(titulo, recipiente)
      && !Regex.IsMatch(pedido, recipiente)) return false;

    if (Regex.IsMatch(pedido, @"\blego\b") && !Regex.IsMatch(pedido, @"\b(?:livro|guia|manual)\b")
      && Regex.IsMatch(titulo, @"\b(?:livro|guia|manual|instructions|handbook|step-by-step)\b")) return false;

    return !Regex.IsMatch(pedido, @"\bkit\s+\d+\s+shampoos?\b")
      || !Regex.IsMatch(titulo, @"\b(?:condicionador|mascara|leave-in)\b");
  }
}

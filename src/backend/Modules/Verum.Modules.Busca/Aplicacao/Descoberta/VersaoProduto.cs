using System.Text.RegularExpressions;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class VersaoProduto
{
  private const string Playstation = @"\bplaystation\s*5\b";

  private const string AcessorioPlaystation = @"\b(?:controle|dualsense|suporte|capa|jogo|portal)\b|\b(?<!com )(?<!sem )leitor\b";

  private const string DispositivoDeArmazenamento = @"\b(?:iphone\s*\d*|celular|smartphone|galaxy|samsung\s+[as]\d+|redmi|poco|moto|ipad|tablet|kindle|ssd|hd\s+externo|pen\s*drive|microsd)\b";

  private static readonly Regex Capacidade = new(@"\b(\d+)\s*(tb|gb)\b", RegexOptions.Compiled);

  public static Func<string, string?>? ParaConsulta(string consulta)
  {
    if (Regex.IsMatch(consulta, Playstation) && !Regex.IsMatch(consulta, AcessorioPlaystation))
      return EdicaoPlaystation;

    return Regex.IsMatch(consulta, DispositivoDeArmazenamento) ? Armazenamento : null;
  }

  private static string? EdicaoPlaystation(string nome)
  {
    var titulo = NormalizacaoOferta.Normalizar(nome);

    if (!Regex.IsMatch(titulo, @"\bconsole\b|^(?:sony\s+)?" + Playstation)) return null;

    var digital = Regex.IsMatch(titulo, @"\b(?:edicao\s+digital|digital\s+edition|slim\s+digital|sem\s+leitor)\b|" + Playstation + @"\s+digital\b");

    var comLeitor = Regex.IsMatch(titulo, @"\b(?:com\s+leitor(?!\s+(?:digital|de\s+cartao))|com\s+unidade\s+de\s+disco|disc\s+edition)\b");

    return digital == comLeitor ? null : digital ? "Digital" : "Com leitor";
  }

  private static string? Armazenamento(string nome)
  {
    var titulo = NormalizacaoOferta.Normalizar(nome);

    if (Regex.IsMatch(titulo, @"\b(?:expansivel|suporta|compativel|ate\s+\d+\s*(?:gb|tb))\b")
      || Regex.IsMatch(titulo, @"\b\d+\s*gb\s*(?:ram|vram)\s+\d+\s*(?:gb|tb)\b")) return null;

    var semRam = Regex.Replace(titulo, @"\b(?:ram|vram)\s*:?\s*\d+\s*gb\b", "");

    semRam = Regex.Replace(semRam, @"\b\d+\s*gb\s*(?:de\s+)?(?:ram|vram)\b", "");

    var capacidades = Capacidade.Matches(semRam).Select(x => $"{x.Groups[1].Value} {x.Groups[2].Value.ToUpperInvariant()}")
      .Distinct().Take(2).ToArray();

    return capacidades.Length == 1 ? capacidades[0] : null;
  }
}

using System.Text.RegularExpressions;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class PoliticaConsultaLoja
{
  private const int LimiteConsulta = 500;

  private static readonly IReadOnlyDictionary<string, string> ConsultasEquivalentes = new Dictionary<string, string>
  {
    ["acai"] = "polpa de açaí",
    ["tv"] = "smart tv",
    ["controle dualsense"] = "controle sony dualsense"
  };

  private static readonly (string Padrao, string Substituicao)[] AjustesPorPadrao =
  [
    (@"^mouse\s+(?=\S+\s+.+\d)", "")
  ];

  private static readonly (string Fonte, string Complemento, Func<string, string, bool> Divergencia)[] ConsultasAlternativas =
  [
    ("amazon", " livro português", (consulta, titulo) => IdentidadeProduto.EdicaoIncompativel(consulta, titulo))
  ];

  public static string Preparar(string consulta)
  {
    var corrigida = NormalizacaoOferta.CorrigirGrafia(consulta).Trim();

    if (ConsultasEquivalentes.TryGetValue(NormalizacaoOferta.Normalizar(corrigida), out var equivalente))
      return equivalente;

    foreach (var (padrao, substituicao) in AjustesPorPadrao)
    {
      var ajustada = Regex.Replace(corrigida, padrao, substituicao, RegexOptions.IgnoreCase);

      if (ajustada != corrigida) return ajustada;
    }

    return corrigida;
  }

  public static string? SugerirAlternativa(string fonte, string consulta, IReadOnlyList<ItemConsultaLoja> itens)
  {
    foreach (var regra in ConsultasAlternativas)
    {
      if (regra.Fonte != fonte || consulta.Length + regra.Complemento.Length > LimiteConsulta) continue;

      if (itens.Any(item => item.Campos.TryGetValue("nome", out var nome) && nome is not null
        && NormalizacaoOferta.Corresponde(consulta, nome) && regra.Divergencia(consulta, nome)))
        return consulta + regra.Complemento;
    }

    return null;
  }
}

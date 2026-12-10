using System.Text.Json;
using Verum.Modules.Busca.Contratos.DTOs;
using Verum.Modules.Busca.Dominio;
using Verum.Modules.Busca.Infraestrutura.Persistencia;
using Verum.Modules.Catalogo.Contratos;
using Verum.Modules.Ofertas.Contratos.Descoberta;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal static class SnapshotBusca
{
  public static async Task<IReadOnlyList<OfertaConsultada>> ObterAtuaisAsync(Dominio.Busca busca,
    ICatalogoDescobertaService catalogo, IOfertasDescobertaService ofertas, CancellationToken cancellationToken)
  {
    var variantes = await catalogo.ResolverAsync(busca.ConsultaNormalizada, cancellationToken);

    if (variantes.Length == 0) return [];

    return (await ofertas.ObterAtuaisAsync(variantes, cancellationToken))
      .Where(x => NormalizacaoOferta.Relevancia(busca.ConsultaOriginal, x.Nome) > 30m).ToArray();
  }

  public static void AdicionarOfertas(BuscaDbContext db, Guid resultadoId, IReadOnlyList<OfertaResultado> ranking)
  {
    foreach (var item in ranking)
      db.OfertasResultado.Add(new ResultadoOferta(resultadoId, item.OfertaId, item.VarianteId, (short)item.Posicao,
        ClassificacaoOferta.Alternativa, item.Pontuacao, item.PontuacaoPreco, item.PontuacaoConfianca,
        item.PontuacaoAtualizacao, item.Explicacao, JsonSerializer.Serialize(item)));
  }
}

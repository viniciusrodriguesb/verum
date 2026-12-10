using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Verum.BuildingBlocks.Erros;
using Verum.BuildingBlocks.Identidade;
using Verum.Modules.Acesso.Contratos;
using Verum.Modules.Busca.Aplicacao.Descoberta.Configuracoes;
using Verum.Modules.Busca.Contratos;
using Verum.Modules.Busca.Contratos.Cache;
using Verum.Modules.Busca.Contratos.DTOs;
using Verum.Modules.Busca.Dominio;
using Verum.Modules.Busca.Infraestrutura.Persistencia;
using Verum.Modules.Catalogo.Contratos;
using Verum.Modules.Ofertas.Contratos.Descoberta;
using BuscaEntidade = Verum.Modules.Busca.Dominio.Busca;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal sealed class BuscaService(BuscaDbContext db, IOptions<BuscaOptions> options, IBuscaCache cache,
  IAcessoBuscaService acesso, ICatalogoDescobertaService catalogo, IOfertasDescobertaService ofertas,
  ISendEndpointProvider? sender = null) : IBuscaService
{
  private static readonly TimeSpan JanelaEntrega = TimeSpan.FromMinutes(1);

  public async Task<BuscaAceita> SolicitarAsync(AtorBusca ator, SolicitarBusca pedido, CancellationToken cancellationToken)
  {
    if (sender is null)
      throw new ErroAplicacaoException("BUSCA_INDISPONIVEL", "O serviço de busca está indisponível.", TipoErro.Indisponivel);

    var consulta = Validacao.Texto(pedido.Consulta, nameof(pedido.Consulta), 500);

    var chave = Validacao.Texto(pedido.ChaveIdempotencia, nameof(pedido.ChaveIdempotencia), 100);

    await acesso.PrepararAsync(ator, cancellationToken);

    await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

    await db.Database.ExecuteSqlInterpolatedAsync(
      $"SELECT pg_advisory_xact_lock(hashtextextended({ator.Chave}, 710003))", cancellationToken);

    var existente = await db.Buscas.Include(x => x.Resultado).SingleOrDefaultAsync(x => x.ContaId == ator.ContaId
      && x.VisitanteId == ator.VisitanteId && x.ChaveIdempotencia == chave, cancellationToken);

    if (existente is not null)
    {
      if (existente.ConsultaOriginal != consulta)
        throw new ErroAplicacaoException("IDEMPOTENCIA_CONFLITO", "A chave já foi usada com outra consulta.", TipoErro.Conflito);

      return new(existente.Id, existente.Status.ToString(), existente.Resultado?.QuantidadeExibida > 0);
    }

    var busca = new BuscaEntidade(chave, consulta, DateTimeOffset.UtcNow.AddSeconds(options.Value.PrazoSegundos),
      contaId: ator.ContaId, visitanteId: ator.VisitanteId);

    await acesso.ReservarAsync(ator, busca.Id, busca.ExpiraEm.Add(JanelaEntrega), db.Database.GetDbConnection(),
      transacao.GetDbTransaction(), cancellationToken);

    db.Buscas.Add(busca);

    var etapa = new BuscaEtapa(busca.Id, EtapaBusca.Recepcao);

    etapa.Finalizar(true);

    db.Etapas.Add(etapa);

    var resultadoDisponivel = await TentarEntregaImediataAsync(busca, cancellationToken);

    var endpoint = await sender.GetSendEndpoint(new Uri("queue:" + options.Value.FilaSolicitacoes));

    await endpoint.Send(new BuscaSolicitada(busca.Id), context => context.CorrelationId = busca.Id, cancellationToken);

    await db.SaveChangesAsync(cancellationToken);

    await transacao.CommitAsync(cancellationToken);

    return new(busca.Id, busca.Status.ToString(), resultadoDisponivel);
  }

  private async Task<bool> TentarEntregaImediataAsync(BuscaEntidade busca, CancellationToken cancellationToken)
  {
    if (!options.Value.EntregaImediataHabilitada || !NormalizacaoOferta.ConsultaEspecifica(busca.ConsultaOriginal))
      return false;

    var atuais = await SnapshotBusca.ObterAtuaisAsync(busca, catalogo, ofertas, cancellationToken);

    if (atuais.Count < options.Value.MinimoOfertas) return false;

    var fundamentadas = await ofertas.ObterFundamentosRankingAsync(atuais, cancellationToken);

    var ranking = RankingOfertas.Classificar(fundamentadas, options.Value.MaximoResultados, busca.ConsultaOriginal);

    if (ranking.Count < options.Value.MinimoOfertas) return false;

    var resultado = new ResultadoBusca(busca.Id, RankingOfertas.Versao, atuais.Count, ranking.Count, false);

    db.Resultados.Add(resultado);

    SnapshotBusca.AdicionarOfertas(db, resultado.Id, ranking);

    return true;
  }

  public async Task<IReadOnlyList<BuscaHistorico>> ObterHistoricoAsync(AtorBusca ator, CancellationToken cancellationToken)
  {
    if (!ator.ContaId.HasValue)
      throw new ErroAplicacaoException("HISTORICO_REQUER_CONTA", "Entre para acessar o histórico da sua conta.", TipoErro.AcessoNegado);

    return await db.Buscas.AsNoTracking().Where(x => x.ContaId == ator.ContaId && x.VisitanteId == null)
      .OrderByDescending(x => x.IniciadaEm).ThenByDescending(x => x.Id).Take(50)
      .Select(x => new BuscaHistorico(x.Id, x.ConsultaOriginal, x.Status.ToString(), x.IniciadaEm, x.ConcluidaEm))
      .ToArrayAsync(cancellationToken);
  }

  public async Task<BuscaConsulta> ObterAsync(AtorBusca ator, Guid buscaId, CancellationToken cancellationToken)
  {
    var busca = await db.Buscas
                        .AsNoTracking()
                        .Include(x => x.Resultado)
                        .SingleOrDefaultAsync(x => x.Id == buscaId && x.ContaId == ator.ContaId && x.VisitanteId == ator.VisitanteId, cancellationToken)
      ?? throw new ErroAplicacaoException("BUSCA_NAO_ENCONTRADA", "Busca não encontrada.", TipoErro.NaoEncontrado);

    var inicial = !busca.ConcluidaEm.HasValue;

    if (inicial && busca.Resultado is null)
    {
      var expirou = busca.ExpiraEm.Add(JanelaEntrega) <= DateTimeOffset.UtcNow;

      return new(busca.Id, (expirou ? StatusBusca.Expirada : busca.Status).ToString(),
        busca.EtapaAtual.ToString(), expirou, null, expirou ? "PRAZO_ESGOTADO" : null,
        busca.QuantidadeFontesConsultadas, busca.QuantidadeFontesComSucesso, busca.QuantidadeFontesComFalha, []);
    }

    var armazenado = inicial ? null : await cache.ObterResultadoAsync<BuscaConsulta>(buscaId, cancellationToken);

    if (armazenado is not null) return await EntregarAsync(ator, busca, armazenado, cancellationToken);

    var snapshots = await db.OfertasResultado
                            .AsNoTracking()
                            .Where(x => x.Resultado.BuscaId == buscaId)
                            .OrderBy(x => x.Posicao)
                            .Select(x => x.OfertaSnapshot)
                            .ToArrayAsync(cancellationToken);

    var ofertas = snapshots.Select(x => JsonSerializer.Deserialize<OfertaResultado>(x)!).ToArray();

    var resultado = new BuscaConsulta(busca.Id, inicial ? nameof(StatusBusca.Concluida) : busca.Status.ToString(),
      inicial ? nameof(EtapaBusca.Resultado) : busca.EtapaAtual.ToString(), busca.ResultadoParcial,
      busca.MotivoSemResultado?.ToString(), busca.CodigoErro, busca.QuantidadeFontesConsultadas,
      busca.QuantidadeFontesComSucesso, busca.QuantidadeFontesComFalha, ofertas,
      Atualizando: inicial && busca.ExpiraEm > DateTimeOffset.UtcNow);

    if (!inicial)
      await cache.ArmazenarResultadoAsync(buscaId, resultado,
        ofertas.Length > 0 ? ofertas.Min(x => x.ValidaAte) : DateTimeOffset.UtcNow.AddMinutes(1), cancellationToken);

    return await EntregarAsync(ator, busca, resultado, cancellationToken);
  }

  private async Task<BuscaConsulta> EntregarAsync(AtorBusca ator, BuscaEntidade busca, BuscaConsulta resultado,
    CancellationToken cancellationToken)
  {
    var entregavel = Revalidar(resultado, busca.ConsultaOriginal);

    if (entregavel.Ofertas.Count > 0)
      await acesso.ConfirmarEntregaAsync(ator, busca.Id, cancellationToken);

    return entregavel;
  }

  internal static BuscaConsulta Revalidar(BuscaConsulta resultado, string consulta)
  {
    var classificarVersao = VersaoProduto.ParaConsulta(NormalizacaoOferta.Normalizar(consulta));

    var elegiveis = resultado.Ofertas.Where(x => NormalizacaoOferta.Relevancia(consulta, x.Nome) > 30m)
      .Select((x, indice) => x with { Posicao = indice + 1, VersaoProduto = classificarVersao?.Invoke(x.Nome) })
      .ToArray();

    return elegiveis.Length == resultado.Ofertas.Count ? resultado with { Ofertas = elegiveis } : resultado with
    {
      Ofertas = elegiveis,

      Parcial = true,

      CodigoErro = "CORRESPONDENCIA_REVALIDADA"
    };
  }
}

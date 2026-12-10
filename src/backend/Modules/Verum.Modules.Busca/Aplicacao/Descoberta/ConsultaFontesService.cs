using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Verum.Modules.Busca.Aplicacao.Descoberta.Configuracoes;
using Verum.Modules.Busca.Aplicacao.Descoberta.DTOs;
using Verum.Modules.Busca.Contratos.InteligenciaArtificial;
using Verum.Modules.Ofertas.Contratos.Descoberta;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;


internal sealed class ConsultaFontesService(IConsultaLoja lojas, IDescobertaProdutosIaService ia, IOptions<BuscaOptions> options, ILogger<ConsultaFontesService> logger)
{
  public async Task<ColetaOfertas> ConsultarAsync(string consulta, int quantidadeExistente, CancellationToken cancellationToken, CancellationToken cancelamentoHost = default)
  {
    var config = options.Value;

    var coletas = await Task.WhenAll(config.Lojas.Distinct(StringComparer.OrdinalIgnoreCase)
      .Select(fonte => ConsultarLojaAsync(fonte, consulta, cancellationToken, cancelamentoHost)));

    var itens = coletas.SelectMany(x => x.Itens).DistinctBy(x => x.Url).ToList();

    var fontes = coletas.Select(x => x.Diagnostico).ToList();

    await VerificarCandidatasAsync(consulta, itens, fontes, cancellationToken, cancelamentoHost);

    if (quantidadeExistente + itens.Count < config.MinimoOfertas)
      await AdicionarFallbackIaAsync(consulta, itens, fontes, cancellationToken, cancelamentoHost);

    return new(itens.DistinctBy(x => x.Url).ToArray(), fontes);
  }

  private async Task VerificarCandidatasAsync(string consulta, List<OfertaDescoberta> itens, List<DiagnosticoFonte> fontes,
    CancellationToken prazo, CancellationToken cancelamentoHost)
  {
    if (prazo.IsCancellationRequested) return;

    var principais = itens.OrderBy(x => NormalizacaoOferta.Correspondencia(consulta, x.Nome))
      .ThenByDescending(x => NormalizacaoOferta.Relevancia(consulta, x.Nome)).Take(3).ToArray();

    using var verificacao = CancellationTokenSource.CreateLinkedTokenSource(prazo);

    verificacao.CancelAfter(TimeSpan.FromSeconds(6));

    try
    {
      var verificacoes = await Task.WhenAll(principais.Select(x => lojas.VerificarAnuncioAsync(x.Fonte, x.Url, verificacao.Token)))
        .WaitAsync(verificacao.Token);

      for (var i = 0; i < principais.Length; i++)
      {
        var item = principais[i];

        var verificada = verificacoes[i];

        if (verificada is null) continue;

        var titulo = verificada.Titulo ?? item.Nome;

        if (verificada.Disponivel == false
          || IdentidadeProduto.ItemIncompativel(NormalizacaoOferta.Normalizar(consulta),
            NormalizacaoOferta.Normalizar(titulo),
            NormalizacaoOferta.Normalizar(verificada.Categoria ?? ""))
          || IdentidadeProduto.EdicaoIncompativel(consulta, titulo, verificada.Idioma)
          || IdentidadeProduto.CondicaoIncompativel(NormalizacaoOferta.Normalizar(consulta), verificada.Condicao ?? "")
          || verificada.PrecoTotal.HasValue && !item.CondicaoPreco.Contains("PIX", StringComparison.OrdinalIgnoreCase)
            && verificada.PrecoTotal != item.Preco)
        {
          itens.Remove(item);

          var fonte = fontes.FindIndex(x => x.Fonte == item.Fonte);

          if (fonte >= 0)
            fontes[fonte] = fontes[fonte] with { Aceitos = fontes[fonte].Aceitos - 1, Codigo = "CANDIDATOS_REVALIDADOS" };
        }
        else
          itens[itens.IndexOf(item)] = item with
          {
            Disponivel = verificada.Disponivel ?? item.Disponivel,
            Condicao = verificada.Condicao ?? item.Condicao,
            Vendedor = verificada.Vendedor ?? item.Vendedor
          };
      }
    }
    catch (OperationCanceledException) when (!cancelamentoHost.IsCancellationRequested) { }
    catch (TimeoutException) { }
  }

  private async Task<(List<OfertaDescoberta> Itens, DiagnosticoFonte Diagnostico)> ConsultarLojaAsync(
    string fonte, string consulta, CancellationToken cancellationToken, CancellationToken cancelamentoHost)
  {
    var inicio = DateTimeOffset.UtcNow;

    if (!lojas.Disponivel) return (Itens: new List<OfertaDescoberta>(), Diagnostico: new DiagnosticoFonte(
      fonte, false, "Ignorada", 0, 0, "DESATIVADA", inicio, DateTimeOffset.UtcNow));

    try
    {
      using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

      prazo.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutFonteSegundos));

      var resultado = await lojas.ConsultarAsync(fonte, PoliticaConsultaLoja.Preparar(consulta), prazo.Token)
        .WaitAsync(prazo.Token);

      var validas = FiltrarOfertas(resultado, fonte, consulta);

      if (validas.Count == 0 && PoliticaConsultaLoja.SugerirAlternativa(fonte, consulta, resultado.Itens) is { } alternativa)
      {
        resultado = await ReconsultarAsync(resultado, alternativa, prazo.Token, cancellationToken);

        validas = FiltrarOfertas(resultado, fonte, consulta);
      }

      return (Itens: validas, Diagnostico: new DiagnosticoFonte(fonte, false, "Concluida",
        resultado.Itens.Count + resultado.Descartados.Count, validas.Count,
        resultado.CodigoParcial ?? (resultado.LimiteAtingido ? "LIMITE_ATINGIDO"
          : validas.Count < resultado.Itens.Count + resultado.Descartados.Count ? "CANDIDATOS_DESCARTADOS" : null),
        inicio, DateTimeOffset.UtcNow));
    }
    catch (Exception erro) when (!cancelamentoHost.IsCancellationRequested)
    {
      logger.LogWarning("Fonte {Fonte} indisponível: {TipoErro}.", fonte, erro.GetType().Name);

      return (Itens: new List<OfertaDescoberta>(), Diagnostico: new DiagnosticoFonte(fonte, false, "Falhou", 0, 0,
        erro is OperationCanceledException or TimeoutException ? "TIMEOUT"
          : erro is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests }
            ? "FONTE_BLOQUEADA" : "FONTE_INDISPONIVEL", inicio, DateTimeOffset.UtcNow));
    }
  }

  private static List<OfertaDescoberta> FiltrarOfertas(ResultadoConsultaLoja resultado, string fonte, string consulta) =>
    resultado.Itens.Select(x => NormalizacaoOferta.DaLoja(x, fonte, consulta, resultado.ConsultadaEm))
      .OfType<OfertaDescoberta>().ToList();

  private async Task<ResultadoConsultaLoja> ReconsultarAsync(ResultadoConsultaLoja anterior,
    string alternativa, CancellationToken prazo, CancellationToken cancelamentoBusca)
  {
    try
    {
      var nova = await lojas.ConsultarAsync(anterior.Loja, alternativa, prazo).WaitAsync(prazo);

      return nova with
      {
        Itens = nova.Itens.Concat(anterior.Itens).DistinctBy(x => x.Url).ToArray(),
        Descartados = anterior.Descartados.Concat(nova.Descartados).ToArray(),
        LimiteAtingido = anterior.LimiteAtingido || nova.LimiteAtingido,
        CodigoParcial = nova.CodigoParcial ?? anterior.CodigoParcial
      };
    }
    catch (Exception erro) when (!cancelamentoBusca.IsCancellationRequested)
    {
      logger.LogDebug("Consulta alternativa indisponível: {TipoErro}.", erro.GetType().Name);

      return anterior with { CodigoParcial = anterior.CodigoParcial ?? "RECONSULTA_INDISPONIVEL" };
    }
  }

  private async Task AdicionarFallbackIaAsync(
    string consulta, List<OfertaDescoberta> itens, List<DiagnosticoFonte> fontes,
    CancellationToken cancellationToken, CancellationToken cancelamentoHost)
  {
    var inicioIa = DateTimeOffset.UtcNow;

    if (!ia.Disponivel || cancellationToken.IsCancellationRequested)
    {
      fontes.Add(new("ia", true, "Ignorada", 0, 0, cancellationToken.IsCancellationRequested ? "PRAZO_ESGOTADO" : "IA_NAO_CONFIGURADA",
        inicioIa, DateTimeOffset.UtcNow));
    }
    else
    {
      try
      {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        prazo.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutIaSegundos));

        var resposta = await ia.ConsultarAsync(consulta, prazo.Token).WaitAsync(prazo.Token);

        var validas = resposta.Resultado.Produtos.Select(x => NormalizacaoOferta.DaIa(x, consulta, DateTimeOffset.UtcNow))
          .OfType<OfertaDescoberta>().ToArray();

        itens.AddRange(validas);

        fontes.Add(new("ia", true, "Concluida", resposta.Resultado.Produtos.Length + resposta.Descartados.Count, validas.Length,
          validas.Length < resposta.Resultado.Produtos.Length + resposta.Descartados.Count ? "CANDIDATOS_DESCARTADOS" : null,
          inicioIa, DateTimeOffset.UtcNow));
      }
      catch (Exception erro) when (!cancelamentoHost.IsCancellationRequested)
      {
        logger.LogWarning("Fallback IA indisponível: {TipoErro}.", erro.GetType().Name);

        fontes.Add(new("ia", true, "Falhou", 0, 0,
          erro is OperationCanceledException or TimeoutException ? "TIMEOUT" : "IA_INDISPONIVEL", inicioIa, DateTimeOffset.UtcNow));
      }
    }
  }
}

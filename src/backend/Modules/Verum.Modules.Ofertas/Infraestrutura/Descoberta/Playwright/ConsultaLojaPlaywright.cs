using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Verum.BuildingBlocks.Erros;
using Verum.Modules.Ofertas.Contratos.Descoberta;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;
using Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Configuracoes;

namespace Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright;

internal sealed class ConsultaLojaPlaywright(NavegadorPlaywright navegador, IOptions<PlaywrightOptions> options, ILogger<ConsultaLojaPlaywright> logger) : IConsultaLoja
{
  public bool Disponivel => options.Value.Enabled;

  public async Task<VerificacaoAnuncio?> VerificarAnuncioAsync(string loja, string url, CancellationToken cancellationToken = default)
  {
    if (!Disponivel || !options.Value.Lojas.TryGetValue(loja, out var config)
      || !MesmoAnuncio(url, config.UrlBusca.Replace("{consulta}", "", StringComparison.Ordinal), compararCaminho: false))
      return null;

    using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

    prazo.CancelAfter(TimeSpan.FromSeconds(5));

    try
    {
      return await navegador.ExecutarAsync<VerificacaoAnuncio?>(
        (context, token) => LerAnuncioAsync(context, url, token), prazo.Token);
    }
    catch (Exception erro) when (!cancellationToken.IsCancellationRequested
      && erro is OperationCanceledException or PlaywrightException or TimeoutException)
    {
      logger.LogDebug("Não foi possível verificar o anúncio da loja {Loja}: {TipoErro}.", loja, erro.GetType().Name);

      return null;
    }
  }

  private static async Task<VerificacaoAnuncio?> LerAnuncioAsync(IBrowserContext context, string url, CancellationToken token)
  {
    await context.RouteAsync("**/*", route => MesmoAnuncio(url, route.Request.Url, compararCaminho: false)
      && route.Request.ResourceType == "document" ? route.ContinueAsync() : route.AbortAsync());

    var page = await context.NewPageAsync();

    var resposta = await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.DOMContentLoaded });

    if (resposta is null || !MesmoAnuncio(url, page.Url)) return null;

    if (resposta.Status is 404 or 410) return new VerificacaoAnuncio(false);

    if (!resposta.Ok) return null;

    var dados = await page.EvaluateAsync<string?[]>("""
      () => {
        const meta = name => document.querySelector('meta[property="product:' + name + '"], meta[itemprop="' + name + '"]')?.content;
        const ld = [...document.querySelectorAll('script[type="application/ld+json"]')].flatMap(script => {
          try {
            const data = JSON.parse(script.textContent);
            return data?.['@graph'] ?? data ?? [];
          } catch { return []; }
        });
        const tipo = (obj, nome) => [obj?.['@type']].flat().includes(nome);
        const products = ld.filter(x => tipo(x, 'Product'));
        const product = products.length === 1 ? products[0] : null;
        const offer = tipo(product?.offers, 'Offer') ? product.offers : null;
        const breadcrumbs = ld.filter(x => tipo(x, 'BreadcrumbList'));
        const items = breadcrumbs.length === 1 && Array.isArray(breadcrumbs[0].itemListElement)
          ? [...breadcrumbs[0].itemListElement].sort((a, b) => a?.position - b?.position) : [];
        const title = typeof product?.name === 'string' ? product.name.trim() : null;
        const category = typeof product?.category === 'string' ? product.category.trim() : null;
        const trail = items.map(x => x?.name ?? x?.item?.name).filter(x => typeof x === 'string' && x.trim());
        const leaf = title && trail.at(-1)?.trim().toLowerCase() === title.toLowerCase()
          ? trail.at(-2) : trail.at(-1);
        const book = ld.filter(x => tipo(x, 'Book'));
        const language = book.length === 1 ? book[0].inLanguage : product?.inLanguage;
        const categoryFromNav = [...document.querySelectorAll('#wayfinding-breadcrumbs_feature_div li a, nav[aria-label="Breadcrumb"] li a')]
          .at(-1)?.textContent?.trim();
        const availability = offer?.availability ?? meta('availability') ?? document.querySelector('#availability')?.textContent?.trim();
        return [availability ?? null, offer?.itemCondition ?? meta('itemCondition') ?? null,
          offer?.seller?.name ?? null, (offer?.priceCurrency ?? meta('price:currency')) === 'BRL'
            ? String(offer?.price ?? meta('price:amount') ?? '') : null,
          (category || meta('category') || categoryFromNav || (title ? leaf : null))?.slice(0, 300) ?? null,
          title?.slice(0, 500) ?? null, typeof language === 'string' ? language.slice(0, 30) : null];
      }
      """);

    token.ThrowIfCancellationRequested();

    bool? disponivel = dados[0]?.Trim().ToLowerInvariant() switch
    {
      "http://schema.org/instock" or "https://schema.org/instock" or "em estoque" or "in stock" => true,
      "http://schema.org/outofstock" or "https://schema.org/outofstock" or "indisponível" or "temporariamente fora de estoque" => false,
      _ => null
    };

    var condicao = dados[1]?.Split('/').Last().ToLowerInvariant() switch
    {
      "newcondition" => "novo",
      "usedcondition" => "usado",
      "refurbishedcondition" => "recondicionado",
      _ => null
    };

    var temPreco = NormalizacaoPreco.Tentar(dados[3], out var preco)
      || decimal.TryParse(dados[3], System.Globalization.NumberStyles.AllowDecimalPoint,
        System.Globalization.CultureInfo.InvariantCulture, out preco);

    return new VerificacaoAnuncio(disponivel, condicao, dados[2], temPreco && preco > 0 ? preco : null, dados[4], dados[5], dados[6]);
  }

  private static bool MesmoAnuncio(string original, string destino, bool compararCaminho = true) =>
    Uri.TryCreate(original, UriKind.Absolute, out var a) && Uri.TryCreate(destino, UriKind.Absolute, out var b)
    && a.Scheme is "https" or "http" && a.Scheme == b.Scheme && a.IdnHost == b.IdnHost && a.Port == b.Port
    && string.IsNullOrEmpty(a.UserInfo) && string.IsNullOrEmpty(b.UserInfo)
    && (!compararCaminho || a.AbsolutePath.TrimEnd('/') == b.AbsolutePath.TrimEnd('/') && a.Query == b.Query);

  public Task<ResultadoConsultaLoja> ConsultarAsync(string loja, string consulta, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(consulta) || consulta.Length > 500)
      throw ErroAplicacaoException.Validacao("Informe uma consulta com até 500 caracteres.", nameof(consulta));

    if (!options.Value.Enabled)
      throw new InvalidOperationException("Habilite Playwright:Enabled para consultar lojas.");

    if (string.IsNullOrWhiteSpace(loja) || !options.Value.Lojas.TryGetValue(loja, out var config))
      throw new ArgumentException("Loja não configurada.", nameof(loja));

    var url = new Uri(config.UrlBusca.Replace("{consulta}", Uri.EscapeDataString(consulta), StringComparison.Ordinal));

    return navegador.ExecutarAsync((context, token) => ConsultarPaginaAsync(context, config, loja, consulta, url, token), cancellationToken);
  }

  private async Task<ResultadoConsultaLoja> ConsultarPaginaAsync(
    IBrowserContext context, LojaPlaywrightOptions config, string loja, string consulta, Uri url, CancellationToken cancellationToken)
  {
    await context.RouteAsync("**/*", async route =>
    {
      if (!Permitida(route.Request.Url, config)) await route.AbortAsync();
      else await route.ContinueAsync();
    });

    await context.RouteWebSocketAsync("**/*", socket => socket.CloseAsync());

    var page = await context.NewPageAsync();

    var itens = new List<ItemConsultaLoja>();

    var descartados = new List<ItemLojaDescartado>();

    var urls = new HashSet<string>(StringComparer.Ordinal);

    var paginas = new HashSet<string>(StringComparer.Ordinal);

    var limiteAtingido = false;

    var navegacaoPorClique = false;

    for (var numero = 1; numero <= config.MaxPaginas; numero++)
    {
      cancellationToken.ThrowIfCancellationRequested();

      if (!Permitida(url.AbsoluteUri, config))
        throw new InvalidOperationException("A navegação saiu dos hosts configurados para a loja.");

      if (!navegacaoPorClique && !paginas.Add(url.AbsoluteUri)) break;

      int quantidade;

      try
      {
        await PrepararPaginaAsync(page, config, consulta, url, numero == 1, !navegacaoPorClique);

        quantidade = await AguardarItensAsync(page, config, cancellationToken);
      }
      catch (Exception erro) when (itens.Count > 0 && ErroDePaginacao(erro, cancellationToken))
      {
        return new(loja, DateTimeOffset.UtcNow, itens, descartados, limiteAtingido, "PAGINACAO_INTERROMPIDA");
      }

      var cards = page.Locator(config.Itens);

      limiteAtingido |= quantidade > config.MaxItens;

      if (quantidade == 0) break;

      foreach (var lote in Enumerable.Range(0, Math.Min(quantidade, config.MaxItens)).Chunk(8))
      {
        cancellationToken.ThrowIfCancellationRequested();

        var coletados = await Task.WhenAll(lote.Select(async indice =>
          (Indice: indice, Item: await ExtrairItemAsync(cards.Nth(indice), page.Url, config))));

        foreach (var (indice, item) in coletados)
        {
          if (item is null)
          {
            descartados.Add(new(numero, indice, "CAMPOS_INVALIDOS"));

            logger.LogDebug("Item descartado na loja {Loja}, página {Pagina}, índice {Indice}.", loja, numero, indice);

            continue;
          }

          if (urls.Add(item.Url)) itens.Add(item);

          if (itens.Count >= config.MaxItens)
            return new(loja, DateTimeOffset.UtcNow, itens, descartados, true);
        }
      }

      if (config.ProximaPagina is null) break;

      var proxima = page.Locator(config.ProximaPagina);

      if (await proxima.CountAsync() == 0) break;

      if (numero == config.MaxPaginas)
        return new(loja, DateTimeOffset.UtcNow, itens, descartados, true);

      try
      {
        url = await PrepararProximaPaginaAsync(page, cards, proxima, config);
      }
      catch (Exception erro) when (itens.Count > 0 && ErroDePaginacao(erro, cancellationToken))
      {
        return new(loja, DateTimeOffset.UtcNow, itens, descartados, limiteAtingido, "PAGINACAO_INTERROMPIDA");
      }

      navegacaoPorClique = config.PaginacaoPorClique;
    }

    return new(loja, DateTimeOffset.UtcNow, itens, descartados, limiteAtingido);
  }

  private static bool ErroDePaginacao(Exception erro, CancellationToken cancellationToken) =>
    !cancellationToken.IsCancellationRequested && erro is HttpRequestException or TimeoutException or PlaywrightException or InvalidOperationException;

  private async Task<Uri> PrepararProximaPaginaAsync(IPage page, ILocator cards, ILocator proxima, LojaPlaywrightOptions config)
  {
    if (!config.PaginacaoPorClique)
    {
      var proximaUrl = ResolverLink(page.Url, await proxima.GetAttributeAsync("href"), config)
        ?? throw new InvalidOperationException("Link de paginação inválido.");

      return new Uri(proximaUrl);
    }

    var primeiroLink = string.IsNullOrWhiteSpace(config.LinkProduto) ? cards.First : cards.First.Locator(config.LinkProduto);

    var hrefAnterior = await primeiroLink.GetAttributeAsync("href")
      ?? throw new InvalidOperationException("Não foi possível identificar a página atual.");

    await proxima.ClickAsync();

    // Aguarda troca real dos resultados em páginas SPA, não uma pausa arbitrária.
    await Microsoft.Playwright.Assertions.Expect(primeiroLink).Not.ToHaveAttributeAsync("href", hrefAnterior,
      new() { Timeout = options.Value.TimeoutAcaoSegundos * 1000 });

    return new Uri(page.Url);
  }

  private static async Task PrepararPaginaAsync(
    IPage page, LojaPlaywrightOptions config, string consulta, Uri url, bool prepararBusca, bool navegar)
  {
    if (navegar)
    {
      var response = await page.GotoAsync(url.AbsoluteUri, new() { WaitUntil = WaitUntilState.DOMContentLoaded });

      if (response is null || !response.Ok)
        throw new HttpRequestException("A loja retornou uma resposta HTTP inválida.", null, response is null ? null : (System.Net.HttpStatusCode)response.Status);
    }

    if (!Permitida(page.Url, config))
      throw new InvalidOperationException("O redirecionamento saiu dos hosts configurados.");

    if (prepararBusca)
    {
      if (config.BotaoPreparacao is not null && await page.Locator(config.BotaoPreparacao).IsVisibleAsync())
        await page.Locator(config.BotaoPreparacao).ClickAsync();

      if (config.CampoBusca is not null)
      {
        await page.Locator(config.CampoBusca).FillAsync(consulta);

        if (config.BotaoBusca is null) await page.Locator(config.CampoBusca).PressAsync("Enter");
        else await page.Locator(config.BotaoBusca).ClickAsync();
      }
    }
  }

  private async Task<int> AguardarItensAsync(IPage page, LojaPlaywrightOptions config, CancellationToken cancellationToken)
  {
    var marcadores = config.Bloqueio is null ? config.ResultadosProntos : config.ResultadosProntos + ", " + config.Bloqueio;

    await page.Locator(marcadores).First.WaitForAsync(new() { State = WaitForSelectorState.Visible });

    if (config.Bloqueio is not null && await page.Locator(config.Bloqueio).First.IsVisibleAsync())
      throw new HttpRequestException("A loja bloqueou a consulta automatizada.", null, System.Net.HttpStatusCode.Forbidden);

    var cards = page.Locator(config.Itens);

    var espera = System.Diagnostics.Stopwatch.StartNew();

    var quantidade = await cards.CountAsync();

    // A hidratação de páginas SPA pode substituir os cards logo após o marcador ficar visível.
    // Aguarda novamente dentro do prazo da ação, sem interpretar a troca temporária como lista vazia.
    while (quantidade == 0 && (config.SemResultados is null || !await page.Locator(config.SemResultados).First.IsVisibleAsync()))
    {
      if (espera.Elapsed >= TimeSpan.FromSeconds(options.Value.TimeoutAcaoSegundos))
        throw new InvalidOperationException("Layout da loja não corresponde aos seletores configurados.");

      await Task.Delay(50, cancellationToken);

      quantidade = await cards.CountAsync();
    }

    return quantidade;
  }

  private static async Task<ItemConsultaLoja?> ExtrairItemAsync(ILocator card, string pagina, LojaPlaywrightOptions config)
  {
    var campos = new Dictionary<string, string?>();

    var valido = true;

    foreach (var (nome, campo) in config.Campos)
    {
      var locator = string.IsNullOrWhiteSpace(campo.Seletor) ? card : card.Locator(campo.Seletor);

      var count = await locator.CountAsync();

      var texto = count == 1 ? (campo.Atributo is null
        ? await locator.InnerTextAsync() : await locator.GetAttributeAsync(campo.Atributo))?.Trim() : null;

      if (texto is not null && campo.PadraoExtracao is not null)
      {
        var correspondencia = Regex.Match(texto, campo.PadraoExtracao, RegexOptions.None, TimeSpan.FromMilliseconds(100));

        texto = correspondencia.Success ? correspondencia.Value.Trim() : null;
      }

      campos[nome] = nome == "imagem" ? ResolverLink(pagina, texto, config) : texto;

      if (campo.Obrigatorio && string.IsNullOrWhiteSpace(texto)) valido = false;
    }

    var link = string.IsNullOrWhiteSpace(config.LinkProduto) ? card : card.Locator(config.LinkProduto);

    var href = await link.CountAsync() == 1 ? await link.GetAttributeAsync("href") : null;

    var destino = ResolverLink(pagina, href, config);

    if (destino is not null && config.CaminhoProdutoPadrao is not null)
    {
      var caminho = Regex.Match(new Uri(destino).PathAndQuery, config.CaminhoProdutoPadrao,
        RegexOptions.None, TimeSpan.FromMilliseconds(100));

      destino = caminho.Success ? new Uri(new Uri(destino).GetLeftPart(UriPartial.Authority) + caminho.Value).AbsoluteUri : null;
    }

    return valido && destino is not null ? new(destino, campos) : null;
  }

  private static string? ResolverLink(string pagina, string? href, LojaPlaywrightOptions config) =>
    !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(new Uri(pagina), href, out var uri) && Permitida(uri.AbsoluteUri, config)
      ? uri.AbsoluteUri : null;

  internal static bool Permitida(string url, LojaPlaywrightOptions config) =>
    Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
    && string.IsNullOrEmpty(uri.UserInfo)
    && config.HostsPermitidos.Contains(uri.IdnHost, StringComparer.OrdinalIgnoreCase);
}

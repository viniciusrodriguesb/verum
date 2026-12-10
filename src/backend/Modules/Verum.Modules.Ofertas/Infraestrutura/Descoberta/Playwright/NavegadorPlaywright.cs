using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright.Configuracoes;

namespace Verum.Modules.Ofertas.Infraestrutura.Descoberta.Playwright;

internal sealed class NavegadorPlaywright : IAsyncDisposable
{
  private static readonly TimeSpan PrazoEncerramentoContexto = TimeSpan.FromSeconds(3);

  private static readonly TimeSpan PrazoInicializacao = TimeSpan.FromSeconds(10);

  private readonly PlaywrightOptions _options;

  private readonly ILogger<NavegadorPlaywright> _logger;

  private readonly SemaphoreSlim _vagas;

  private readonly SemaphoreSlim _inicializacao = new(1, 1);

  private readonly CancellationTokenSource _encerramento = new();

  private IPlaywright? _playwright;

  private IBrowser? _browser;

  public NavegadorPlaywright(IOptions<PlaywrightOptions> options, ILogger<NavegadorPlaywright> logger)
  {
    _options = options.Value;

    _logger = logger;

    _vagas = new SemaphoreSlim(_options.ConsultasSimultaneas, _options.ConsultasSimultaneas);
  }

  public async Task<T> ExecutarAsync<T>(Func<IBrowserContext, CancellationToken, Task<T>> executar, CancellationToken cancellationToken)
  {
    using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _encerramento.Token);

    prazo.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutTotalSegundos));

    var etapa = "espera por vaga";

    var entrou = false;

    IBrowser? browser = null;

    Task<IBrowserContext>? abertura = null;

    Task<T>? operacao = null;

    try
    {
      await _vagas.WaitAsync(prazo.Token);

      entrou = true;

      etapa = "inicialização";

      browser = await ObterBrowserAsync(prazo.Token);

      prazo.Token.ThrowIfCancellationRequested();

      etapa = "abertura do contexto";

      abertura = browser.NewContextAsync(new()
      {
        Locale = "pt-BR",
        TimezoneId = "America/Sao_Paulo",
        AcceptDownloads = false,
        ServiceWorkers = ServiceWorkerPolicy.Block
      });

      var context = await abertura.WaitAsync(prazo.Token);

      context.SetDefaultTimeout(_options.TimeoutAcaoSegundos * 1000);

      context.SetDefaultNavigationTimeout(_options.TimeoutAcaoSegundos * 1000);

      prazo.Token.ThrowIfCancellationRequested();

      etapa = "consulta";

      operacao = executar(context, prazo.Token);

      return await operacao.WaitAsync(prazo.Token);
    }
    catch (OperationCanceledException) when (prazo.IsCancellationRequested && !_encerramento.IsCancellationRequested)
    {
      _logger.LogDebug("Operação do Chromium cancelada durante {EtapaPlaywright}.", etapa);

      if (cancellationToken.IsCancellationRequested) throw;

      throw new TimeoutException($"O Chromium excedeu o prazo durante {etapa}.");
    }
    finally
    {
      try
      {
        if (abertura is not null) await EncerrarContextoAsync(abertura, browser!);
      }
      finally
      {
        if (operacao is not null) ObservarFalha(operacao);

        if (entrou) _vagas.Release();
      }
    }
  }

  private async Task EncerrarContextoAsync(Task<IBrowserContext> abertura, IBrowser browser)
  {
    Task pendente = abertura;

    try
    {
      var contexto = await abertura.WaitAsync(PrazoEncerramentoContexto);

      pendente = contexto.CloseAsync();

      await pendente.WaitAsync(PrazoEncerramentoContexto);
    }
    catch (TimeoutException)
    {
      ObservarFalha(pendente);

      await RecuperarBrowserAsync(browser, ReferenceEquals(pendente, abertura) ? "abertura" : "encerramento");
    }
    catch (PlaywrightException)
    {
      if (!ReferenceEquals(pendente, abertura) && browser.IsConnected)
        await RecuperarBrowserAsync(browser, "encerramento");
    }
  }

  private async Task RecuperarBrowserAsync(IBrowser browser, string etapa)
  {
    await _inicializacao.WaitAsync();

    try
    {
      if (!ReferenceEquals(_browser, browser)) return;

      _logger.LogWarning("Reiniciando Chromium após falha na etapa de {EtapaPlaywright} do contexto.", etapa);

      DesconectarBrowser();
    }
    finally
    {
      _inicializacao.Release();
    }
  }

  private static void ObservarFalha(Task tarefa) =>
    _ = tarefa.ContinueWith(falha => _ = falha.Exception, CancellationToken.None,
      TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

  private void DesconectarBrowser()
  {
    _browser = null;

    _playwright?.Dispose();

    _playwright = null;
  }

  private async Task<IBrowser> ObterBrowserAsync(CancellationToken cancellationToken)
  {
    await _inicializacao.WaitAsync(cancellationToken);

    try
    {
      cancellationToken.ThrowIfCancellationRequested();

      if (_browser?.IsConnected == true) return _browser;

      DesconectarBrowser();

      var inicializacao = Microsoft.Playwright.Playwright.CreateAsync();

      try
      {
        _playwright = await inicializacao.WaitAsync(PrazoInicializacao, cancellationToken);
      }
      catch
      {
        _ = inicializacao.ContinueWith(tarefa =>
        {
          if (tarefa.IsCompletedSuccessfully) tarefa.Result.Dispose();
          else _ = tarefa.Exception;
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        throw;
      }

      var abertura = _playwright.Chromium.LaunchAsync(new() { Headless = true, Timeout = (float)PrazoInicializacao.TotalMilliseconds });

      try
      {
        _browser = await abertura.WaitAsync(PrazoInicializacao, cancellationToken);

        return _browser;
      }
      catch
      {
        ObservarFalha(abertura);

        DesconectarBrowser();

        throw;
      }
    }
    finally
    {
      _inicializacao.Release();
    }
  }

  public async ValueTask DisposeAsync()
  {
    await _encerramento.CancelAsync();

    for (var i = 0; i < _options.ConsultasSimultaneas; i++) await _vagas.WaitAsync();

    DesconectarBrowser();

    _encerramento.Dispose();

    _vagas.Dispose();

    _inicializacao.Dispose();
  }
}

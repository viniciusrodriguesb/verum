using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Verum.Modules.Acesso.Aplicacao.Configuracoes;
using Verum.Modules.Radar.Contratos.Configuracoes;
using Verum.BuildingBlocks.Erros;
using Verum.Modules.Assinaturas.Contratos;
using Verum.Modules.Assinaturas.Contratos.DTOs;
using Verum.Modules.Contas.Contratos;

namespace Verum.Api.Controllers;

public sealed class AssinaturasController(IAssinaturasService assinaturas, IContaService contas,
  IOptions<AcessoOptions> acesso, IOptions<RadarOptions> radar) : AppController
{
  [AllowAnonymous]
  [HttpGet("comparativo")]
  public async Task<ActionResult<IReadOnlyList<PlanoComparativo>>> Comparativo(CancellationToken cancellationToken)
  {
    var disponiveis = await assinaturas.ListarPlanosAsync(cancellationToken);

    var codigos = new[] { "VISITANTE", "FREE", "BUSCA_PLUS", "VERUM_PLUS" };

    return Ok(codigos.Select(codigo =>
    {
      var plano = disponiveis.FirstOrDefault(x => x.Codigo == codigo);

      var gratuito = codigo is "VISITANTE" or "FREE";

      var limite = codigo == "VISITANTE" ? acesso.Value.LimiteVisitanteDiario
        : codigo == "FREE" ? acesso.Value.LimiteFreeDiario : acesso.Value.LimitePagoDiario;

      return new PlanoComparativo(codigo, limite, codigo != "VISITANTE",
        gratuito ? 0 : plano?.ValorMensal, plano?.Moeda ?? "BRL", plano is not null,
        codigo == "VERUM_PLUS" ? radar.Value.LimiteMonitoramentos : 0,
        codigo == "VERUM_PLUS" ? radar.Value.IntervaloVerificacaoMinutos : 0,
        codigo == "VERUM_PLUS" && radar.Value.Habilitado);
    }).ToArray());
  }

  [HttpGet("planos")]
  public async Task<ActionResult<IReadOnlyList<PlanoConsulta>>> Planos(CancellationToken cancellationToken) =>
    Ok(await assinaturas.ListarPlanosAsync(cancellationToken));

  [HttpPost]
  public async Task<ActionResult<AssinaturaConsulta>> Criar(SolicitarAssinatura pedido, CancellationToken cancellationToken)
  {
    Response.Headers.CacheControl = "no-store";

    if (!EmailConfirmado())
      throw new ErroAplicacaoException("EMAIL_NAO_CONFIRMADO", "Confirme seu e-mail para iniciar uma assinatura.", TipoErro.AcessoNegado);

    var conta = await SincronizarContaAsync(contas, cancellationToken);

    return Ok(await assinaturas.CriarAsync(conta.Id, conta.Email, pedido, cancellationToken));
  }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<AssinaturaConsulta>>> Listar(CancellationToken cancellationToken)
  {
    Response.Headers.CacheControl = "no-store";

    var conta = await SincronizarContaAsync(contas, cancellationToken);

    return Ok(await assinaturas.ListarAsync(conta.Id, cancellationToken));
  }

  [HttpGet("{id:guid}")]
  public async Task<ActionResult<AssinaturaConsulta>> Obter(Guid id, CancellationToken cancellationToken)
  {
    Response.Headers.CacheControl = "no-store";

    var conta = await SincronizarContaAsync(contas, cancellationToken);

    return Ok(await assinaturas.ObterAsync(conta.Id, id, cancellationToken));
  }

  [HttpPost("{id:guid}/cancelamento")]
  public async Task<IActionResult> Cancelar(Guid id, CancellationToken cancellationToken)
  {
    var conta = await SincronizarContaAsync(contas, cancellationToken);

    await assinaturas.CancelarAsync(conta.Id, id, cancellationToken);

    return Accepted();
  }
}

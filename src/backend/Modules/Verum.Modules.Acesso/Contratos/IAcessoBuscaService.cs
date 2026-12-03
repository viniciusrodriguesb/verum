using System.Data.Common;
using Verum.BuildingBlocks.Identidade;
using Verum.Modules.Acesso.Contratos.DTOs;

namespace Verum.Modules.Acesso.Contratos;

public interface IAcessoBuscaService
{
  Task PrepararAsync(AtorBusca ator, CancellationToken cancellationToken);

  Task<AcessoBusca> ObterAsync(AtorBusca ator, CancellationToken cancellationToken);

  Task ReservarAsync(AtorBusca ator, Guid buscaId, DateTimeOffset reservaAte, DbConnection conexao, DbTransaction transacao,
    CancellationToken cancellationToken);
  Task ConfirmarEntregaAsync(AtorBusca ator, Guid buscaId, CancellationToken cancellationToken);
  Task LiberarReservaAsync(Guid buscaId, DbConnection conexao, DbTransaction transacao, CancellationToken cancellationToken);
}

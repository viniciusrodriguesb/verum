using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Verum.Modules.Acesso.Contratos;
using Verum.Modules.Busca.Contratos;
using Verum.Modules.Busca.Infraestrutura.Persistencia;

namespace Verum.Modules.Busca.Aplicacao.Descoberta;

internal sealed class FalhaBuscaService(BuscaDbContext db, IAcessoBuscaService acesso) : IFalhaBuscaService
{
  public async Task RegistrarAsync(Guid buscaId, CancellationToken cancellationToken)
  {
    if (buscaId == Guid.Empty) return;

    await db.Database.OpenConnectionAsync(cancellationToken);

    try
    {
      await db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_lock(hashtextextended({buscaId.ToString()}, 710004))", cancellationToken);

      var busca = await db.Buscas.SingleOrDefaultAsync(x => x.Id == buscaId, cancellationToken);

      if (busca is null || busca.ConcluidaEm.HasValue) return;

      busca.RegistrarFalhaTecnica();

      await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

      await acesso.LiberarReservaAsync(busca.Id, db.Database.GetDbConnection(), transacao.GetDbTransaction(), cancellationToken);

      await db.SaveChangesAsync(cancellationToken);

      await transacao.CommitAsync(cancellationToken);
    }
    finally
    {
      try
      {
        await db.Database.ExecuteSqlInterpolatedAsync(
          $"SELECT pg_advisory_unlock(hashtextextended({buscaId.ToString()}, 710004))", CancellationToken.None);
      }
      finally
      {
        await db.Database.CloseConnectionAsync();
      }
    }
  }
}

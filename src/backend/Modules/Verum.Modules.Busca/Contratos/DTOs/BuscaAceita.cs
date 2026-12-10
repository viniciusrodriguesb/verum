namespace Verum.Modules.Busca.Contratos.DTOs;

public sealed record BuscaAceita(Guid Id, string Status, bool ResultadoDisponivel = false);

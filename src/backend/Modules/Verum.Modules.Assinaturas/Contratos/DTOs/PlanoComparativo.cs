namespace Verum.Modules.Assinaturas.Contratos.DTOs;

public sealed record PlanoComparativo(string Codigo, int BuscasDiarias, bool ExigeConta,
  decimal? ValorMensal, string Moeda, bool ContratacaoDisponivel, int LimiteRadares,
  int IntervaloRadarMinutos, bool RadarDisponivel);

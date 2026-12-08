namespace Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;

public sealed record VerificacaoAnuncio(bool? Disponivel, string? Condicao = null, string? Vendedor = null,
  decimal? PrecoTotal = null, string? Categoria = null, string? Titulo = null, string? Idioma = null);

namespace Verum.Modules.Busca.Aplicacao.Descoberta.Configuracoes;

public sealed class BuscaOptions
{
  public string FilaSolicitacoes { get; set; } = Contratos.BuscaSolicitada.FilaPadrao;

  public string[] Lojas { get; set; } = ["amazon", "kabum", "kalunga", "decathlon", "madeiramadeira", "nagem"];

  public int MinimoOfertas { get; set; } = 3;

  public bool EntregaImediataHabilitada { get; set; }

  public int IntervaloAtualizacaoSegundos { get; set; } = 120;

  public int MaximoResultados { get; set; } = 12;

  public int PrazoSegundos { get; set; } = 180;

  public int TimeoutFonteSegundos { get; set; } = 45;

  public int TimeoutIaSegundos { get; set; } = 20;

  public int LimiteVisitanteDiario { get; set; } = 1;
}

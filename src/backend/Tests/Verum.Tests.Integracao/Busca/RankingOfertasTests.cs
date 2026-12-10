using Verum.Modules.Busca.Aplicacao.Descoberta;
using Verum.Modules.Ofertas.Contratos.Descoberta.DTOs;
using Xunit;

namespace Verum.Tests.Integracao;

public sealed class RankingOfertasTests
{
  [Theory]
  [InlineData("playstation 5", "Console PlayStation 5 Slim com Controle", "Controle Sony DualSense PlayStation 5")]
  [InlineData("iphone 17", "Smartphone Apple iPhone 17", "Capinha para iPhone 17")]
  [InlineData("ps5", "Console PlayStation 5", "Controle PS5")]
  [InlineData("samsung s25", "Smartphone Samsung Galaxy S25", "Gshield Película para Samsung Galaxy S25")]
  [InlineData("samsung s25", "Samsung Galaxy S25 256GB", "Fone De Ouvido Bluetooth Para Samsung S25")]
  [InlineData("samsung s25", "Samsung Galaxy S25 256GB", "JETech Protetor de Tela para Samsung Galaxy S25")]
  public void ProdutoPrincipalPrecedeAcessorioMesmoComConfiancaInferior(string consulta, string principal, string acessorio)
  {
    var resultado = RankingOfertas.Classificar([Oferta(acessorio, 100m), Oferta(principal, 50m)], 12, consulta);

    Assert.Equal(principal, resultado[0].Nome);
  }

  [Fact]
  public void BuscaPorAcessorioNaoRecebePenalizacaoDeAcessorio()
  {
    Assert.True(NormalizacaoOferta.Relevancia("controle ps5", "Controle Sony DualSense PS5") > 30m);
  }

  [Fact]
  public void TelevisaoCorrespondeATvSemPerderResolucao()
  {
    Assert.True(NormalizacaoOferta.Corresponde("televisão 4k", "Smart TV Samsung 55 4K"));

    Assert.False(NormalizacaoOferta.Corresponde("televisão 4k", "Smart TV Samsung Full HD"));
  }

  [Fact]
  public void SelecionaDozeValidasSemDuplicatasModelosDiferentesOuExpiradas()
  {
    var ofertas = Enumerable.Range(0, 16).Select(i => Oferta("SSD Kingston 1TB " + i, 50m)).ToList();

    ofertas.Add(ofertas[0]);

    ofertas.Add(Oferta("SSD Kingston 2TB", 100m));

    ofertas.Add(Oferta("SSD Kingston 1TB", 100m) with { ValidaAte = DateTimeOffset.UtcNow.AddMinutes(-1) });

    var resultado = RankingOfertas.Classificar(ofertas, 12, "ssd kingston 1tb");

    Assert.Equal(12, resultado.Count);

    Assert.Equal(12, resultado.Select(x => x.Url).Distinct().Count());

    Assert.Equal(Enumerable.Range(1, 12), resultado.Select(x => x.Posicao));
  }

  [Theory]
  [InlineData("amazon", "R$ 1.299,90", "preco")]
  [InlineData("teste", "1,299.90", "precoPix")]
  [InlineData("kabum", "1.299,90", "precoPix")]
  public void NormalizaPrecoTotalSemInventarPix(string fonte, string preco, string campo)
  {
    var item = new ItemConsultaLoja("https://loja.example/produto/1", new Dictionary<string, string?>
    {
      ["nome"] = "SSD Kingston 1TB",

      [campo] = preco
    });

    var oferta = NormalizacaoOferta.DaLoja(item, fonte, "ssd kingston", DateTimeOffset.UtcNow);

    Assert.NotNull(oferta);

    Assert.Equal(1299.90m, oferta.Preco);

    Assert.Equal(campo == "precoPix", oferta.CondicaoPreco.Contains("PIX"));
  }

  [Theory]
  [InlineData("ssd kingston nv3 1tb", "SSD Kingston NV3 1 TB", true)]
  [InlineData("ssd kingston nv3 1tb", "SSD Kingston NV1 2TB PCIe 3.0", false)]
  [InlineData("samsung s25", "Samsung Galaxy S24 25W", false)]
  [InlineData("cabo scsi hd68", "Cabo SCSI HD50 68 pinos", false)]
  [InlineData("O homem mais rico da Babilônia", "HOMEM MAIS RICO DA BABILONIA, O - ED. ECONOMICA", true)]
  [InlineData("1984 George Orwell", "1984 - Autor George Orwell", true)]
  public void PreservaModelosCapacidadesEAcentos(string consulta, string titulo, bool corresponde)
  {
    Assert.Equal(corresponde, NormalizacaoOferta.Corresponde(consulta, titulo));
  }

  [Theory]
  [InlineData("PS5 Slim", "Console PlayStation 5 Slim Digital 825GB", "Digital")]
  [InlineData("PS5 Slim", "Console PlayStation 5 Slim 1TB com leitor de disco", "Com leitor")]
  [InlineData("PS5 Slim", "Console PlayStation 5 Slim 1TB", null)]
  [InlineData("PS5 Slim", "Console PlayStation 5 Slim Edição Digital com leitor", null)]
  [InlineData("leitor PS5 Slim", "Unidade de disco para PlayStation 5 Slim Digital", null)]
  [InlineData("iPhone 15", "Apple iPhone 15 128GB", "128 GB")]
  [InlineData("iPhone 16 Pro Max", "Apple iPhone 16 Pro Max 256GB", "256 GB")]
  [InlineData("Samsung S25", "Galaxy S25 128 GB 8 GB RAM", "128 GB")]
  [InlineData("Galaxy A55", "Galaxy A55 256 GB, RAM: 8 GB", "256 GB")]
  [InlineData("Galaxy A55", "Galaxy A55 8 GB RAM 256 GB", null)]
  [InlineData("Xiaomi Redmi Note 13", "Redmi Note 13 128GB ou 256GB", null)]
  [InlineData("SSD Kingston", "SSD Kingston NV2 1TB", "1 TB")]
  [InlineData("SSD Kingston", "SSD Kingston compatível com até 1 TB", null)]
  [InlineData("monitor lg 24", "Monitor LG 24 com 8GB de memória", null)]
  [InlineData("RTX 4060", "RTX 4060 GDDR6 8GB", null)]
  [InlineData("Dom Casmurro", "Dom Casmurro edição digital", null)]
  public void IdentificaSomenteVersaoExplicitaEAplicavel(string consulta, string titulo, string? esperada)
  {
    var classificar = VersaoProduto.ParaConsulta(NormalizacaoOferta.Normalizar(consulta));

    Assert.Equal(esperada, classificar?.Invoke(titulo));
  }

  [Fact]
  public void EntregaVersaoDoSnapshotEConservaCondicaoDaFonte()
  {
    const string consulta = "iPhone 15";

    var ranking = RankingOfertas.Classificar(
      [Oferta("Apple iPhone 15 128 GB", 80m) with { CondicaoProduto = "Novo" }, Oferta("Apple iPhone 15 256 GB", 80m)],
      12, consulta);

    var entrega = BuscaService.Revalidar(new(Guid.NewGuid(), "Concluida", "Resultado", false, null, null, 1, 1, 0,
      ranking), consulta);

    Assert.Contains(entrega.Ofertas, x => x.VersaoProduto == "128 GB" && x.CondicaoProduto == "Novo");

    Assert.Contains(entrega.Ofertas, x => x.VersaoProduto == "256 GB" && x.CondicaoProduto is null);

    Assert.Equal(ranking.Select(x => x.OfertaId), entrega.Ofertas.Select(x => x.OfertaId));
  }

  private static OfertaConsultada Oferta(string nome, decimal confianca) => new(
    Guid.NewGuid(), Guid.NewGuid(), nome, "https://loja.example/produto/" + Guid.NewGuid(), 500m,
    "Preço anunciado", null, "teste", confianca, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(15));
}

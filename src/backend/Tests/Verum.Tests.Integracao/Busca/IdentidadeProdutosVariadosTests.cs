using Verum.Modules.Busca.Aplicacao.Descoberta;
using Xunit;

namespace Verum.Tests.Integracao;

public sealed class IdentidadeProdutosVariadosTests
{
  [Theory]
  [InlineData("macbook air m2", "adaptador hub para macbook air m2", "", true)]
  [InlineData("moto g54", "pel�cula para moto g54", "", true)]
  [InlineData("tv", "receptor vivensis tv sat", "", true)]
  [InlineData("acai", "mesa de centro ripada acai", "", true)]
  [InlineData("iphone 15", "iphone 15", "eletronicos > acessorios para celulares", true)]
  [InlineData("iphone 15", "iphone 15 com cabo", "eletronicos > smartphones", false)]
  [InlineData("pelicula moto g54", "pelicula para moto g54", "acessorios para celulares", false)]
  [InlineData("controle dualsense", "controle sem fio dualsense para playstation 5", "", false)]
  [InlineData("macbook air m2", "instellar compativel com macbook air m2", "", true)]
  [InlineData("macbook air m2", "macbook air m2 compativel com monitores", "", false)]
  [InlineData("controle dualsense", "base dock carregamento duplo compativel com controle dualsense", "", true)]
  [InlineData("tv", "roku streaming stick full hd tv", "", true)]
  [InlineData("tv", "smart tv com roku streaming integrado", "tvs e acessorios", false)]
  [InlineData("acai", "balcao gaveteiro acai com rodizios", "", true)]
  [InlineData("acai", "colher espatula para sorvete acai", "", true)]
  [InlineData("acai", "polpa de acai congelada", "", false)]
  [InlineData("controle dualsense", "estacao de carregamento para controle dualsense", "", true)]
  [InlineData("tv", "tv stick 4k ultra hd", "", true)]
  [InlineData("tv stick", "tv stick 4k ultra hd", "", false)]
  [InlineData("mouse logitech mx master 3s", "fita antiderrapante para mouse logitech mx master 3s", "", true)]
  [InlineData("mouse logitech mx master 3s", "mouse sem fio logitech mx master 3s", "", false)]
  public void IdentificaCategoriaETipoSemExigirMetadados(string consulta, string titulo, string categoria, bool incompativel) =>
    Assert.Equal(incompativel, IdentidadeProduto.ItemIncompativel(consulta, titulo, categoria));

  [Theory]
  [InlineData("Hábitos Atômicos", "Hábitos atómicos: Cambios pequeños, resultados extraordinarios", null, true)]
  [InlineData("Hábitos Atômicos", "Hábitos Atômicos", "es-MX", true)]
  [InlineData("Hábitos Atômicos", "Hábitos Atômicos: Pequenas mudanças", "pt-BR", false)]
  [InlineData("Hábitos Atômicos edição em espanhol", "Hábitos atómicos: Cambios pequeños", "es", false)]
  [InlineData("Galaxi A55", "Samsung Galaxy A55", null, false)]
  public void DistingueIdiomaSemTratarAcentoComoIdentidadeUnica(string consulta, string titulo, string? idioma, bool incompativel) =>
    Assert.Equal(incompativel, IdentidadeProduto.EdicaoIncompativel(consulta, titulo, idioma));

  [Fact]
  public void CorrigeMarcaAntesDeConsultarLojaPreservandoModelo()
  {
    Assert.Equal("galaxy A55", PoliticaConsultaLoja.Preparar("Galaxi A55"));
    Assert.True(NormalizacaoOferta.Corresponde("Galaxi A55", "Samsung Galaxy A55"));
    Assert.False(NormalizacaoOferta.Corresponde("Galaxi A55", "Samsung Galaxy A54"));
  }

  [Theory]
  [InlineData("Açaí", "polpa de açaí")]
  [InlineData("TV", "smart tv")]
  [InlineData("Mouse Logitech MX Master 3S", "Logitech MX Master 3S")]
  [InlineData("Mouse para jogos", "Mouse para jogos")]
  public void RefinaAConsultaEnviadaSemAlterarOTextoOriginal(string consulta, string esperado) =>
    Assert.Equal(esperado, PoliticaConsultaLoja.Preparar(consulta));

  [Theory]
  [InlineData("Hábitos Atômicos", "Resumo - Habitos Atomicos - Baseado no livro", false)]
  [InlineData("Hábitos Atômicos", "Hábitos Atômicos: Caderno de Atividades", false)]
  [InlineData("Resumo Hábitos Atômicos", "Resumo - Habitos Atomicos - Baseado no livro", true)]
  [InlineData("Pneu Pirelli Cinturato 175/70 R14", "Pneu Pirelli Cinturato 175/70R14", true)]
  [InlineData("Pneu Pirelli Cinturato 175/70 R14", "Pneu Pirelli Cinturato 175/65R14", false)]
  [InlineData("Whey Protein Growth 900g", "Whey Protein Growth 900 g", true)]
  public void MantemTipoEMedidaPedida(string consulta, string titulo, bool elegivel) =>
    Assert.Equal(elegivel, NormalizacaoOferta.Relevancia(consulta, titulo) > 30m);

  [Theory]
  [InlineData("macbook air m2", "Mouse Bluetooth para MacBook Air M2", false)]
  [InlineData("notebook dell inspiron 15", "Teclado Notebook para Dell Inspiron 15", false)]
  [InlineData("motorola moto g54", "Tela LCD para Motorola Moto G54", false)]
  [InlineData("motorola moto g54", "Tela 6.5 LCD Ampero Compatível Com Motorola Moto G54", false)]
  [InlineData("motorola moto g54", "Película de vidro para Motorola Moto G54", false)]
  [InlineData("controle dualsense", "Analógico DualSense para Controle PS5", false)]
  [InlineData("controle dualsense", "Controle Sem Fio Sony DualSense, PlayStation 5", true)]
  [InlineData("tv", "Antena digital para TV", false)]
  [InlineData("açaí", "Cremeira Pote para Açaí", false)]
  [InlineData("açaí", "Tinta Acrílica Rosa Açaí", false)]
  [InlineData("açaí", "Caixa Térmica 12 Litros Açai Belfix Bel Fix", false)]
  [InlineData("LEGO Classic 10698", "Make Amazing LEGO Animals with Classic Bricks 10698: Step-by-step instructions", false)]
  [InlineData("kit 2 shampoos l'oréal", "Shampoo e Condicionador L'Oréal Kit 2 Shampoos", false)]
  [InlineData("kit 2 shampoos l'oréal", "Kit 2 Shampoos L'Oréal Elseve 400ml", true)]
  [InlineData("cafeteira arno 220v", "Cafeteira Arno 220 V", true)]
  [InlineData("cafeteira arno 220v", "Cafeteira Arno 110 V", false)]
  [InlineData("smart tv 50 4k", "TV 50'' UHD Samsung", true)]
  [InlineData("furadeira bosch", "Furadeira Bosch recondicionada 220V", false)]
  public void FiltraCompatibilidadeEComparaVariantes(string consulta, string titulo, bool valida) =>
    Assert.Equal(valida, NormalizacaoOferta.Relevancia(consulta, titulo) > 30);

  [Theory]
  [InlineData("air fryer mondial", "2 Botões Vermelho Air Fryer Mondial AFN-40 Timer Temperatura", false)]
  [InlineData("aspirador electrolux", "Kit 3 Sacos de aspirador de pó Electrolux CSE10", false)]
  [InlineData("aspirador electrolux", "Rodinha Frontal Original Electrolux Aspirador Erg23", false)]
  [InlineData("aspirador electrolux", "Reservatório Recipiente Coletor de Pó para Aspirador Electrolux STK14", false)]
  [InlineData("aspirador electrolux", "Kit Performance para Robô Aspirador Electrolux", false)]
  [InlineData("panela pressão tramontina", "Anel de Vedação para Panela de Pressão Tramontina", false)]
  [InlineData("aspirador electrolux", "Bocal Bico Acessório Escova Electrolux Aspirador", false)]
  [InlineData("panela pressão tramontina", "Borracha Para Panela de Pressão Tramontina Vancouver", false)]
  [InlineData("playstation 5", "Playstation 5 DualSense Wireless Controller Genshin Impact", false)]
  [InlineData("furadeira bosch", "Bosch Mandril Para Furadeira Com Chave 13Mm", false)]
  [InlineData("panela pressão tramontina", "Peso Pino Panela Pressão Universal Compatível Tramontina", false)]
  [InlineData("óculos natação nabaiji", "Caixa para Óculos de Natação Nabaiji Preta", false)]
  [InlineData("raquete tênis artengo", "Raqueteira para Raquete de Tênis Artengo Preto", false)]
  [InlineData("playstation 5", "Street Fighter 6 Fighters Edition - PlayStation 5", false)]
  [InlineData("playstation 5", "Headset Gamer RGB PC PS4 PS5 Xbox Notebook", false)]
  [InlineData("playstation 5", "Console Playstation 5 Slim com Jogo e Controle Dualsense", true)]
  [InlineData("playstation 5", "Sony PlayStation 5 Slim Digital 825GB", true)]
  [InlineData("air fryer mondial", "Air Fryer Mondial 4L com Botão de Temperatura", true)]
  [InlineData("aspirador electrolux", "Aspirador Electrolux com Saco Descartável", true)]
  [InlineData("furadeira bosch", "Furadeira Bosch com Mandril 13mm", true)]
  [InlineData("panela pressão tramontina", "Panela de Pressão Tramontina com Válvula de Segurança", true)]
  [InlineData("óculos natação nabaiji", "Óculos de Natação Nabaiji com Caixa", true)]
  [InlineData("raquete tênis artengo", "Raquete de Tênis Artengo com Capa", true)]
  [InlineData("saco aspirador electrolux", "Saco para Aspirador Electrolux", true)]
  [InlineData("reservatório aspirador electrolux", "Reservatório para Aspirador Electrolux", true)]
  [InlineData("anel vedação panela pressão tramontina", "Anel de Vedação para Panela de Pressão Tramontina", true)]
  [InlineData("mandril furadeira bosch", "Bosch Mandril para Furadeira", true)]
  [InlineData("botão air fryer mondial", "Botão para Air Fryer Mondial", true)]
  [InlineData("kindle", "Amazon Kindle Paperwhite 16 GB, cor Grafite", true)]
  [InlineData("kinlde", "Amazon Kindle 16 GB, cor Grafite", true)]
  [InlineData("kindle", "Leitor Digital Kindle Paperwhite", true)]
  [InlineData("kindle scribe", "Amazon Kindle Scribe 16GB — Escreva em cadernos, documentos e livros", true)]
  [InlineData("kindle", "Capa magnética para Kindle Paperwhite 16 GB", false)]
  [InlineData("kindle", "Kindle Unlimited assinatura", false)]
  [InlineData("kindle", "O Homem Mais Rico da Babilônia – edição Kindle", false)]
  [InlineData("kindle paperwhite", "Amazon Kindle Paperwhite 16GB User Handbook: A Simple Guide To Setup", false)]
  [InlineData("guia kindle paperwhite", "Guia do Kindle Paperwhite 16 GB", true)]
  [InlineData("kindle paperwhite 32gb", "Amazon Kindle Paperwhite 16 GB", false)]
  [InlineData("capa kindle", "Capa magnética para Kindle Paperwhite 16 GB", true)]
  [InlineData("iphone", "Apple iPhone 17 Pro 256 GB", true)]
  [InlineData("iphone 17", "Apple iPhone 17 Pro 256 GB", false)]
  [InlineData("ssd", "Notebook Dell com SSD 512 GB", false)]
  [InlineData("ssd", "SSD Kingston 512 GB para notebook", true)]
  [InlineData("notebook", "Módulo de Memória Adata para Notebook DDR4", false)]
  [InlineData("notebook", "Notebook Lenovo com SSD 256 GB", true)]
  public void PecasNaoSubstituemProdutoPrincipalMasContinuamPesquisaveis(string consulta, string titulo, bool elegivel) =>
    Assert.Equal(elegivel, NormalizacaoOferta.Relevancia(consulta, titulo) > 30);

  [Theory]
  [InlineData("Kindle", true)]
  [InlineData("notebook", true)]
  [InlineData("iPhone17", true)]
  [InlineData("4k", false)]
  [InlineData("de uma", false)]
  public void AceitaConsultaDeUmaPalavraQuandoOProdutoEhIdentificavel(string consulta, bool especifica) =>
    Assert.Equal(especifica, NormalizacaoOferta.ConsultaEspecifica(consulta));
}

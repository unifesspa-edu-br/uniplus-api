namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

/// <summary>Os campos que o domínio nomeia na distribuição de vagas voltam com o nome que o pedido tem.</summary>
public sealed class TraducaoDosCamposDaDistribuicaoDeVagasTests
{
    [Theory(DisplayName = "O campo do domínio é traduzido para o campo do pedido")]
    [InlineData("modalidades", "modalidadeIds")]
    [InlineData("regraDeAjuste", "regraAjusteCodigo")]
    [InlineData("referenciaDemografica", "referenciaReservaDemograficaId")]
    public void CampoDoDominio_ViraCampoDoPedido(string doDominio, string doPedido) =>
        ConfiguracaoDistribuicaoVagasResolver.TraduzirFieldDoDominio(doDominio).Should().Be(doPedido);

    [Fact(DisplayName = "O campo que o domínio e o pedido nomeiam igual fica como está")]
    public void CampoSemTraducao_FicaComoEsta() =>
        ConfiguracaoDistribuicaoVagasResolver.TraduzirFieldDoDominio("vagasOfertadasBase").Should().Be("vagasOfertadasBase");
}

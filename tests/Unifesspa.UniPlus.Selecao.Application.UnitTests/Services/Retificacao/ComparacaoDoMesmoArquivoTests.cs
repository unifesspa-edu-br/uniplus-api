namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.ComparacaoDeTeste;

/// <summary>
/// O arquivo que criou a versão, comparado de novo com ela, não muda nada: a versão grava os valores que o arquivo omitiu
/// e reordena as listas em que a ordem não tem significado.
/// </summary>
public sealed class ComparacaoDoMesmoArquivoTests
{
    [Theory]
    [InlineData(
        """{"formularios":[{"codigo":"INSCRICAO","itens":[{"codigoDoDado":"NOME","pedirConfirmacao":false}]}]}""",
        """{"formularios":[{"codigo":"INSCRICAO","itens":[{"codigoDoDado":"NOME"}]}]}""")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","noMesmoMomentoDaAnterior":false}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase"}]}}""")]
    [InlineData(
        """{"documentosExigidos":{"exigencias":[{"chave":"ex","formatosPermitidos":{"qualquer":false,"lista":[{"formato":"PDF"}]}}]}}""",
        """{"documentosExigidos":{"exigencias":[{"chave":"ex","formatosPermitidos":{"lista":[{"formato":"PDF"}]}}]}}""")]
    [InlineData(
        """{"documentosExigidos":{"exigencias":[{"chave":"ex","tamanhoMaximoBytes":10485760}]}}""",
        """{"documentosExigidos":{"exigencias":[{"chave":"ex"}]}}""")]
    public void Comparar_CampoOmitidoQueAVersaoGravou_NaoApontaDiferenca(string gravada, string arquivo) =>
        Comparar(gravada, arquivo).Itens.Should().BeEmpty();
}

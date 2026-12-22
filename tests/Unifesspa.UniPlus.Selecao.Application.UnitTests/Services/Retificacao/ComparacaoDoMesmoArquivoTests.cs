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

    [Theory]
    [InlineData(
        """{"documentosExigidos":{"exigencias":[{"chave":"ex","condicoes":[[{"codigoDoDado":"IDADE","operador":"MAIOR_IGUAL","valor":18},{"codigoDoDado":"SEXO","operador":"IGUAL","valor":"M"}]]}]}}""",
        """{"documentosExigidos":{"exigencias":[{"chave":"ex","condicoes":[[{"codigoDoDado":"SEXO","operador":"IGUAL","valor":"M"},{"codigoDoDado":"IDADE","operador":"MAIOR_IGUAL","valor":18}]]}]}}""")]
    [InlineData(
        """{"documentosExigidos":{"exigencias":[{"chave":"ex_a"},{"chave":"ex_b"}]}}""",
        """{"documentosExigidos":{"exigencias":[{"chave":"ex_b"},{"chave":"ex_a"}]}}""")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","publicacoesPrevistas":[{"atoCodigo":"RESULTADO","papel":"DEFINITIVO"},{"atoCodigo":"RESULTADO","papel":"PRELIMINAR"}]}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase","publicacoesPrevistas":[{"atoCodigo":"RESULTADO","papel":"PRELIMINAR"},{"atoCodigo":"RESULTADO","papel":"DEFINITIVO"}]}]}}""")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","tiposDeDecisao":["DEFERIMENTO","INDEFERIMENTO"]}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase","tiposDeDecisao":["INDEFERIMENTO","DEFERIMENTO"]}]}}""")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","bancasRequeridas":[{"chave":"banca_a","tipoBancaCodigo":"HETEROIDENTIFICACAO"},{"chave":"banca_b","tipoBancaCodigo":"ANALISE_DOCUMENTAL"}]}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase","bancasRequeridas":[{"chave":"banca_b","tipoBancaCodigo":"ANALISE_DOCUMENTAL"},{"chave":"banca_a","tipoBancaCodigo":"HETEROIDENTIFICACAO"}]}]}}""")]
    [InlineData(
        """{"formularios":[{"codigo":"HABILITACAO","itens":[{"codigoDoDado":"PARENTE","restricoes":[{"tipo":"OPCOES_PERMITIDAS","entradas":[{"valores":["A","B"]},{"valores":["C"]}]}]}]}]}""",
        """{"formularios":[{"codigo":"HABILITACAO","itens":[{"codigoDoDado":"PARENTE","restricoes":[{"tipo":"OPCOES_PERMITIDAS","entradas":[{"valores":["C"]},{"valores":["B","A"]}]}]}]}]}""")]
    [InlineData(
        """{"formularios":[{"codigo":"F","itens":[{"codigoDoDado":"A","ordem":0},{"codigoDoDado":"B","ordem":2}],"grupos":[{"codigo":"G","ordem":1},{"codigo":"H","ordem":3}]}]}""",
        """{"formularios":[{"codigo":"F","itens":[{"codigoDoDado":"B","ordem":2},{"codigoDoDado":"A","ordem":0}],"grupos":[{"codigo":"H","ordem":3},{"codigo":"G","ordem":1}]}]}""")]
    [InlineData(
        """{"formularios":[{"codigo":"F","grupos":[{"codigo":"G","ordem":0,"subitens":[{"codigoDoDado":"A","ordem":0},{"codigoDoDado":"B","ordem":1}]}]}]}""",
        """{"formularios":[{"codigo":"F","grupos":[{"codigo":"G","ordem":0,"subitens":[{"codigoDoDado":"B","ordem":1},{"codigoDoDado":"A","ordem":0}]}]}]}""")]
    [InlineData(
        """{"cadastroDeReserva":[{"numeroDaChamada":1,"pessoasDaReservaPorVaga":0},{"numeroDaChamada":2,"pessoasDaReservaPorVaga":2}]}""",
        """{"cadastroDeReserva":[{"numeroDaChamada":2,"pessoasDaReservaPorVaga":2},{"numeroDaChamada":1,"pessoasDaReservaPorVaga":0}]}""")]
    public void Comparar_ListaSemOrdemEscritaEmOutraOrdem_NaoApontaDiferenca(string gravada, string arquivo) =>
        Comparar(gravada, arquivo).Itens.Should().BeEmpty();
}

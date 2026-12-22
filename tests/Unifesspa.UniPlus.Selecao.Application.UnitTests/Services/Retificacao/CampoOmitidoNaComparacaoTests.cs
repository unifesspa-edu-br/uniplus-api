namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.ComparacaoDeTeste;

/// <summary>A omissão vale o padrão do esquema ou o requisito que a versão herdou; qualquer outro valor segue como mudança.</summary>
public sealed class CampoOmitidoNaComparacaoTests
{
    [Theory(DisplayName = "Escrever o valor padrão e omiti-lo dizem o mesmo, de qualquer um dos lados")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NUMERO_INSCRICAO"]}}""", "{}")]
    [InlineData("""{"opcoesDeCurso":{"numero":1,"indicaCursoDaListaDeEspera":false}}""", """{"opcoesDeCurso":{"numero":1}}""")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","regraRecurso":{"efeitoSuspensivo":"SUSPENDE","guardaDaVaga":"ATE_O_RESULTADO_DEFINITIVO"}}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase","regraRecurso":{"efeitoSuspensivo":"SUSPENDE"}}]}}""")]
    [InlineData(
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"DOCUMENTO","exigenciaChave":"ex","quantidadeMinima":1}]}}""",
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"DOCUMENTO","exigenciaChave":"ex"}]}}""")]
    [InlineData(
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"QUANTIDADE_MINIMA_DE_ITENS","quantidadeMinima":1}]}}""",
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"QUANTIDADE_MINIMA_DE_ITENS"}]}}""")]
    public void Comparar_ValorPadraoEscritoOuOmitido_NaoApontaDiferenca(string comPadrao, string semPadrao)
    {
        Comparar(comPadrao, semPadrao).Itens.Should().BeEmpty();
        Comparar(semPadrao, comPadrao).Itens.Should().BeEmpty();
    }

    [Theory(DisplayName = "Omitir o campo que a versão gravou com outro valor é mudança")]
    [InlineData(
        """{"formularios":[{"codigo":"INSCRICAO","itens":[{"codigoDoDado":"NOME","pedirConfirmacao":true}]}]}""",
        """{"formularios":[{"codigo":"INSCRICAO","itens":[{"codigoDoDado":"NOME"}]}]}""", "/formularios/0/itens/0/pedirConfirmacao")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","noMesmoMomentoDaAnterior":true}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase"}]}}""", "/cronograma/fases/0/noMesmoMomentoDaAnterior")]
    [InlineData(
        """{"cronograma":{"fases":[{"chave":"fase","regraRecurso":{"guardaDaVaga":"NAO_GUARDA","efeitoSuspensivo":"SUSPENDE"}}]}}""",
        """{"cronograma":{"fases":[{"chave":"fase","regraRecurso":{"efeitoSuspensivo":"SUSPENDE"}}]}}""", "/cronograma/fases/0/regraRecurso/guardaDaVaga")]
    [InlineData(
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"DOCUMENTO","quantidadeMinima":3}]}}""",
        """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"DOCUMENTO"}]}}""", "/documentosExigidos/regrasDeComprovacao/0/quantidadeMinima")]
    public void Comparar_OmissaoDeValorDiferenteDoPadrao_ApontaOCampo(string gravada, string arquivo, string ponteiro) =>
        Comparar(gravada, arquivo).Itens.Should().ContainSingle().Which.Ponteiro.Should().Be(ponteiro);

    [Theory(DisplayName = "O padrão da divulgação é o do bloco inteiro: o bloco escrito sem os campos públicos é mudança")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NUMERO_INSCRICAO"],"justificativa":"Motivo"}}""", """{"divulgacao":{"justificativa":"Motivo"}}""", "/divulgacao/camposPublicos")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NUMERO_INSCRICAO"]}}""", """{"divulgacao":{"justificativa":"Motivo"}}""", "/divulgacao")]
    [InlineData("""{"divulgacao":{"camposPublicos":["NUMERO_INSCRICAO","NOME"],"justificativa":"Motivo"}}""", "{}", "/divulgacao")]
    public void Comparar_DivulgacaoDiferenteDoPadraoDoBloco_ApontaAMudanca(string gravada, string arquivo, string ponteiro) =>
        Comparar(gravada, arquivo).Itens.Should().NotBeEmpty().And.OnlyContain(item => item.Ponteiro == ponteiro);

    [Fact(DisplayName = "A quantidade mínima escrita no grupo que exige todos os itens é mudança, mesmo com o valor padrão")]
    public void Comparar_QuantidadeMinimaNoGrupoQueExigeTodos_ApontaOCampo() =>
        Comparar(
            """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"TODOS_OS_ITENS"}]}}""",
            """{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"TODOS_OS_ITENS","quantidadeMinima":1}]}}""")
            .Itens.Should().ContainSingle().Which.Ponteiro.Should().Be("/documentosExigidos/regrasDeComprovacao/0/quantidadeMinima");

    [Theory(DisplayName = "A exigência mantida que omite o requisito conserva o que a versão gravou")]
    [InlineData("""{"chave":"ex"}""")]
    [InlineData("""{"chave":"ex","tamanhoHerdado":true,"formatosHerdados":true}""")]
    [InlineData("""{"chave":"ex","tamanhoMaximoBytes":null,"formatosPermitidos":null}""")]
    [InlineData("""{"chave":"ex","tamanhoMaximoBytes":10485760,"formatosPermitidos":{"lista":[{"formato":"PDF"}]}}""")]
    public void Comparar_RequisitoOmitidoNaExigenciaMantida_NaoApontaDiferenca(string exigencia) =>
        Comparar(ComExigencias(Gravada), ComExigencias(exigencia)).Itens.Should().BeEmpty();

    [Theory(DisplayName = "O requisito escrito com outro valor na exigência mantida é mudança")]
    [InlineData("""{"chave":"ex","tamanhoMaximoBytes":5242880}""", "tamanhoMaximoBytes")]
    [InlineData("""{"chave":"ex","tamanhoHerdado":true,"tamanhoMaximoBytes":5242880}""", "tamanhoMaximoBytes")]
    [InlineData("""{"chave":"ex","formatosPermitidos":{"qualquer":true}}""", "formatosPermitidos")]
    [InlineData("""{"chave":"ex","formatosPermitidos":{"qualquer":false}}""", "formatosPermitidos")]
    [InlineData("""{"chave":"ex","formatosPermitidos":{"lista":[{"formato":"PNG"}]}}""", "formatosPermitidos")]
    public void Comparar_RequisitoEscritoDiferente_ApontaOCampo(string exigencia, string campo) =>
        Comparar(ComExigencias(Gravada), ComExigencias(exigencia)).Itens.Should().NotBeEmpty()
            .And.OnlyContain(item => item.Ponteiro.StartsWith($"/documentosExigidos/exigencias/0/{campo}", StringComparison.Ordinal));

    [Fact(DisplayName = "O requisito escrito onde a versão não gravou nenhum é mudança")]
    public void Comparar_RequisitoAcrescentado_ApontaOCampo() =>
        Comparar(ComExigencias("""{"chave":"ex"}"""), ComExigencias("""{"chave":"ex","tamanhoMaximoBytes":1024}"""))
            .Itens.Should().ContainSingle().Which.Campo.Should().Be("tamanhoMaximoBytes");

    [Fact(DisplayName = "A exigência nova não herda nada de outra exigência da versão")]
    public void Comparar_ExigenciaNova_EParteIncluida() =>
        Comparar(ComExigencias(Gravada), ComExigencias(Gravada, """{"chave":"nova"}"""))
            .Itens.Should().ContainSingle().Which.Tipo.Should().Be(TipoDaAlteracao.ParteIncluida);

    private const string Gravada = """{"chave":"ex","tamanhoMaximoBytes":10485760,"formatosPermitidos":{"qualquer":false,"lista":[{"formato":"PDF"}]}}""";

    private static string ComExigencias(params string[] exigencias) =>
        $$$"""{"documentosExigidos":{"exigencias":[{{{string.Join(',', exigencias)}}}]}}""";
}

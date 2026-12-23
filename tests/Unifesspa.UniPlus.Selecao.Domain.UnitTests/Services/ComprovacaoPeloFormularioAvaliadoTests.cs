namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenariosDeComprovacao;

/// <summary>Verifica a avaliação da comprovação feita com os dados e as ocorrências de um formulário já avaliado.</summary>
public sealed class ComprovacaoPeloFormularioAvaliadoTests
{
    [Fact(DisplayName = "Pelos documentos enviados, a falta aparece só na ocorrência que não enviou")]
    public void PelosDocumentosEnviados_FaltaNaOcorrenciaQueNaoEnviou()
    {
        DocumentoExigido documento = DocumentoGeral();

        ResultadoDaComprovacao resultado = AvaliacaoDaInscricao.AvaliarComprovacao(
            RegrasDaFamilia(documento), Formulario(Ternario.Verdadeiro), ApresentacoesDaOcorrencia(documento, "m1")).Value!;

        resultado.RegrasNaoAtendidas.Select(static naoAtendida => naoAtendida.OcorrenciaId).Should().Equal("m2");
    }

    [Fact(DisplayName = "Pelo critério informado, decide quem chama, em cada ocorrência")]
    public void PeloCriterioInformado_DecideQuemChama()
    {
        ResultadoDaComprovacao resultado = AvaliacaoDaInscricao.AvaliarComprovacao(
            RegrasDaFamilia(DocumentoGeral()), Formulario(Ternario.Verdadeiro), static (_, ocorrenciaId, _) => ocorrenciaId == "m2").Value!;

        resultado.RegrasNaoAtendidas.Select(static naoAtendida => naoAtendida.OcorrenciaId).Should().Equal("m1");
    }

    [Fact(DisplayName = "O grupo que não aparece no formulário não exige documento de nenhuma ocorrência, nos dois critérios")]
    public void GrupoOculto_NaoExigeDocumento()
    {
        RegrasDeComprovacaoDaVersao regras = RegrasDaFamilia(DocumentoGeral());
        AvaliacaoFormulario formulario = Formulario(Ternario.Falso);

        AvaliacaoDaInscricao.AvaliarComprovacao(regras, formulario, SemApresentacoes).Value!.RegrasNaoAtendidas.Should().BeEmpty();
        AvaliacaoDaInscricao.AvaliarComprovacao(regras, formulario, static (_, _, _) => false).Value!.RegrasNaoAtendidas.Should().BeEmpty();
    }

    [Theory(DisplayName = "Os dados do formulário decidem se a exigência condicional se aplica")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void DadosDoFormulario_DecidemAAplicacao(bool condicao, int quantidadeNaoAtendida)
    {
        RegrasDeComprovacaoDaVersao regras = Regras(RegraDeComprovacao.CriarRegraDeDocumento(DocumentoCondicional("DADO_X"), 0).Value!);
        AvaliacaoFormulario formulario = Formulario(Ternario.Verdadeiro) with { Dados = Dados("DADO_X", condicao) };

        AvaliacaoDaInscricao.AvaliarComprovacao(regras, formulario, static (_, _, _) => false).Value!.RegrasNaoAtendidas.Should().HaveCount(quantidadeNaoAtendida);
    }

    private static RegrasDeComprovacaoDaVersao RegrasDaFamilia(DocumentoExigido documento) =>
        Regras(RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: "FAMILIA").Value!);

    private static AvaliacaoFormulario Formulario(Ternario familiaVisivel) => new(SemDados, [], [],
        [new("FAMILIA", "PAGINA", familiaVisivel, Ternario.Verdadeiro, EstadoDado.Resolvido, true, true, [Membro("m1"), Membro("m2")])], []);

    private static AvaliacaoOcorrencia Membro(string id) => new(id, [], SemDados, EstadoDado.Resolvido);
}

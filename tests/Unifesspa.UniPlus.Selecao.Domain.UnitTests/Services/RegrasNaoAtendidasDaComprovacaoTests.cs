namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenariosDeComprovacao;

/// <summary>Verifica quais regras a avaliação da comprovação aponta como não atendidas e o critério de cumprimento informado por quem chama.</summary>
public sealed class RegrasNaoAtendidasDaComprovacaoTests
{
    [Fact(DisplayName = "A regra não atendida aparece mesmo sem consequência declarada, e a cumprida não aparece")]
    public void DocumentoSemConsequencia_ApareceQuandoPendente()
    {
        DocumentoExigido enviado = DocumentoGeral();
        RegraDeComprovacao regraPendente = RegraDe(DocumentoGeral());

        ResultadoDaComprovacao resultado = Resolver(Regras(RegraDe(enviado), regraPendente), apresentacoes: Apresenta(enviado)).Value!;

        Identificadas(resultado).Should().Equal((regraPendente, SituacaoDaComprovacao.PendenteDeComprovacao, null));
        resultado.ConsequenciasVigentes.Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo de alternativas aparece uma vez, sem as alternativas dele")]
    public void GrupoDeAlternativas_ApareceNoLugarDasAlternativas()
    {
        RegraDeComprovacao grupo = Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, null, RegraDe(DocumentoGeral("ELIMINA_DO_PROCESSO")), RegraDe(DocumentoGeral()));

        ResultadoDaComprovacao resultado = Resolver(Regras(grupo)).Value!;

        Identificadas(resultado).Should().Equal((grupo, SituacaoDaComprovacao.PendenteDeComprovacao, null));
    }

    [Fact(DisplayName = "O grupo que exige todos os itens dá lugar aos itens não atendidos, na ordem deles")]
    public void GrupoDeTodosOsItens_DaLugarAosItens()
    {
        DocumentoExigido enviado = DocumentoGeral();
        RegraDeComprovacao primeira = RegraDe(DocumentoGeral(), ordem: 0);
        RegraDeComprovacao terceira = RegraDe(DocumentoGeral("ELIMINA_DO_PROCESSO"), ordem: 2);
        RegraDeComprovacao grupo = Grupo(FormaDeComprovacao.TodosOsItens, null, primeira, RegraDe(enviado, ordem: 1), terceira);

        ResultadoDaComprovacao resultado = Resolver(Regras(grupo), apresentacoes: Apresenta(enviado)).Value!;

        resultado.RegrasNaoAtendidas.Select(static naoAtendida => naoAtendida.Regra).Should().Equal(primeira, terceira);
        resultado.ConsequenciasVigentes.Should().Equal(new ConsequenciaAplicavel(terceira.Id, FormaDeComprovacao.Documento, "ELIMINA_DO_PROCESSO"));
    }

    [Fact(DisplayName = "A exigência indeterminada conta como não atendida; a que aguarda dados de outra fase, não")]
    public void ExigenciaIndeterminada_ApareceSalvoQuandoAguardaDados()
    {
        RegraDeComprovacao indeterminada = RegraDe(DocumentoCondicional("DADO_X"));
        DocumentoExigido queAguarda = DocumentoGeral("ELIMINA_DO_PROCESSO");

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(
            Regras(indeterminada, RegraDe(queAguarda)), SemDados, SemApresentacoes, null, ExigenciasQueAguardamDados.DeTodasAsPessoas([queAguarda.Id])).Value!;

        Identificadas(resultado).Should().Equal((indeterminada, SituacaoDaComprovacao.AguardandoDados, null));
    }

    [Fact(DisplayName = "A regra repetida aparece só na ocorrência em que não foi atendida")]
    public void RegraRepetida_ApareceNaOcorrenciaNaoAtendida()
    {
        DocumentoExigido documento = DocumentoGeral("ELIMINA_DO_PROCESSO");
        RegraDeComprovacao regra = RegraDaFamilia(documento);

        ResultadoDaComprovacao resultado = Resolver(
            Regras(regra), apresentacoes: ApresentacoesDaOcorrencia(documento, "m1"), ocorrencias: Familia()).Value!;

        Identificadas(resultado).Should().Equal((regra, SituacaoDaComprovacao.PendenteDeComprovacao, "m2"));
        resultado.ConsequenciasVigentes.Should().Equal(new ConsequenciaAplicavel(regra.Id, FormaDeComprovacao.Documento, "ELIMINA_DO_PROCESSO", "m2"));
    }

    [Fact(DisplayName = "O critério informado decide o cumprimento em cada ocorrência")]
    public void CriterioInformado_DecidePorOcorrencia()
    {
        RegraDeComprovacao regra = RegraDaFamilia(DocumentoGeral());

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(
            Regras(regra), SemDados, static (_, ocorrenciaId, _) => ocorrenciaId == "m2", Familia()).Value!;

        Identificadas(resultado).Should().Equal((regra, SituacaoDaComprovacao.PendenteDeComprovacao, "m1"));
    }

    [Fact(DisplayName = "Com o critério informado, a quantidade mínima do documento não é conferida de novo")]
    public void CriterioInformado_DispensaAQuantidade()
    {
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoGeral(), 0, quantidadeMinima: 3).Value!;

        ResultadoDaComprovacao resultado = AvaliadorDaComprovacao.Resolver(Regras(regra), SemDados, static (_, _, _) => true).Value!;

        resultado.SituacoesPorRegra[regra.Id].Should().Be(SituacaoDaComprovacao.Cumprida);
        resultado.RegrasNaoAtendidas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O critério informado não é consultado para grupo nem para documento que não se aplica à pessoa candidata")]
    public void CriterioInformado_ConsultadoSoParaDocumentoAplicavel()
    {
        RegraDeComprovacao aplicavel = RegraDe(DocumentoGeral());
        RegraDeComprovacao naoAplicavel = RegraDe(DocumentoCondicional("DADO_X"), ordem: 1);
        List<RegraDeComprovacao> consultadas = [];

        AvaliadorDaComprovacao.Resolver(Regras(Grupo(FormaDeComprovacao.TodosOsItens, null, aplicavel, naoAplicavel)), Dados("DADO_X", valor: false), Consultar);

        consultadas.Should().Equal(aplicavel);

        bool Consultar(RegraDeComprovacao regra, string? ocorrenciaId, Ternario aplicavel)
        {
            consultadas.Add(regra);
            return true;
        }
    }

    private static IEnumerable<(RegraDeComprovacao Regra, SituacaoDaComprovacao Situacao, string? OcorrenciaId)> Identificadas(ResultadoDaComprovacao resultado) =>
        resultado.RegrasNaoAtendidas.Select(static naoAtendida => (naoAtendida.Regra, naoAtendida.Situacao, naoAtendida.OcorrenciaId));

    private static RegraDeComprovacao RegraDe(DocumentoExigido documento, int ordem = 0) => RegraDeComprovacao.CriarRegraDeDocumento(documento, ordem).Value!;

    private static RegraDeComprovacao RegraDaFamilia(DocumentoExigido documento) =>
        RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, grupoDoFormularioParaRepeticao: "FAMILIA").Value!;

    private static Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> Familia() => OcorrenciasDe("FAMILIA", Ocorrencia("m1"), Ocorrencia("m2"));

    private static RegraDeComprovacao Grupo(FormaDeComprovacao forma, string? consequencia, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(forma, null, consequencia), 0, [], itens).Value!;
}

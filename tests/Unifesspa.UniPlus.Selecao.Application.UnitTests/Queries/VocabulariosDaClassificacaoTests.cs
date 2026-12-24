namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class VocabulariosDaClassificacaoTests
{
    [Fact(DisplayName = "As causas que impedem o cálculo são todas as do enum, na ordem declarada, cada uma com o rótulo e a descrição")]
    public void CausasDaPendencia_OferecemTodasComDescricao()
    {
        IReadOnlyList<CodigoComDescricao<CausaDaPendenciaDoCalculo>> causas =
            ListarCausasDaPendenciaDoCalculoQueryHandler.Handle(new ListarCausasDaPendenciaDoCalculoQuery());

        causas.Select(static causa => causa.Codigo).Should().Equal("CONFLITO_DO_INEP", "CONSULTA_AO_INEP_INCOMPLETA", "SEM_MODALIDADE", "NOTA_AUSENTE",
            "NOTA_DIVERGENTE", "DADO_DE_DESEMPATE_AUSENTE", "LINHAS_DO_INEP_ELIMINADAS", "SEM_CURSO_DA_LISTA_DE_ESPERA");
        causas.Should().OnlyContain(static causa => !string.IsNullOrWhiteSpace(causa.Rotulo) && !string.IsNullOrWhiteSpace(causa.Descricao));
    }

    [Fact(DisplayName = "A leitura exige a pergunta")]
    public void CausasDaPendencia_SemPergunta_Lanca() =>
        FluentActions.Invoking(() => ListarCausasDaPendenciaDoCalculoQueryHandler.Handle(null!)).Should().Throw<ArgumentNullException>();

    [Fact(DisplayName = "As situações no curso são todas as do enum, na ordem declarada, com o rótulo de cada uma")]
    public void SituacoesNoCurso_OferecemTodasComRotulo() =>
        ListarSituacoesNoCursoQueryHandler.Handle(new ListarSituacoesNoCursoQuery()).Select(static s => (s.Codigo, s.Rotulo)).Should().Equal(
            ("ELIMINADA", "Eliminada"), ("CLASSIFICADA", "Classificada"), ("EM_DISPUTA", "Em disputa pela última vaga"),
            ("LISTA_DE_ESPERA", "Na lista de espera"), ("CLASSIFICADA_EM_OUTRO_CURSO", "Classificada em outro curso"),
            ("RESULTADO_NAO_DEFINIDO", "Resultado ainda não definido"), ("NAO_CLASSIFICADA", "Não classificada"));

    [Fact(DisplayName = "A leitura das situações exige a pergunta")]
    public void SituacoesNoCurso_SemPergunta_Lanca() =>
        FluentActions.Invoking(() => ListarSituacoesNoCursoQueryHandler.Handle(null!)).Should().Throw<ArgumentNullException>();
}

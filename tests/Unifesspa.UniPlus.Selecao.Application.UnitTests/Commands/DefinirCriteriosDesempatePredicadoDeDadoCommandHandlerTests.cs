namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDosCriteriosDeDesempate;

/// <summary>
/// O critério de desempate por predicado de dado: o dado vem do vocabulário fechado do catálogo de dados e o
/// predicado precisa do dado, do operador e do valor.
/// </summary>
public sealed class DefinirCriteriosDesempatePredicadoDeDadoCommandHandlerTests
{
    private static CriterioDesempateInput PredicadoDoDado(string? dado, string? operador, string? valor) =>
        CriterioDesempateDeTeste.DaRegra(RegraDeDesempate.CondicaoSobreDado.Codigo()).ComPredicado(dado, operador, valor).Construir();

    [Fact(DisplayName = "Predicado sem dado e sem valor recusa nos dois campos")]
    public async Task Handle_PredicadoSemDadoESemValor_RecusaNosDoisCampos()
    {
        ProcessoSeletivo processo = ProcessoComClassificacaoEnem();
        CenarioDosCriteriosDeDesempate cenario = Com(processo).ComRegra(RegraDeDesempate.CondicaoSobreDado.Codigo());

        Result result = await cenario.DefinirAsync(Comando(processo.Id, PredicadoDoDado(null, "IGUAL", null)));

        result.Errors.Select(static e => e.Field).Should().Equal("criterios[0].parametros.dado", "criterios[0].parametros.valor");
    }

    [Fact(DisplayName = "Handle com DESEMPATE_CONDICAO_SOBRE_DADO sobre dado do vocabulário fechado resolve e persiste")]
    public async Task Handle_PredicadoDado_DadoConhecido_Persiste()
    {
        ProcessoSeletivo processo = NovoProcesso("PSE 2026", TiposDeProcessoDeTeste.EducacaoDoCampo);
        CenarioDosCriteriosDeDesempate cenario = Com(processo).ComRegra(RegraDeDesempate.CondicaoSobreDado.Codigo());

        Result result = await cenario.DefinirAsync(Comando(processo.Id, PredicadoDoDado("PROFESSOR_RURAL", "IGUAL", "true")));

        result.IsSuccess.Should().BeTrue();
        ParametrosDesempatePredicadoDado parametros = (ParametrosDesempatePredicadoDado)processo.CriteriosDesempate.Single().Parametros;
        parametros.Condicao.Dado.Should().Be("PROFESSOR_RURAL");
        parametros.Condicao.Valor.GetBoolean().Should().BeTrue();
    }

    [Fact(DisplayName = "Handle com DESEMPATE_CONDICAO_SOBRE_DADO sobre dado fora do vocabulário fechado recusa")]
    public async Task Handle_PredicadoDado_DadoDesconhecido_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso("PSE 2026", TiposDeProcessoDeTeste.EducacaoDoCampo);
        CenarioDosCriteriosDeDesempate cenario = Com(processo).ComRegra(RegraDeDesempate.CondicaoSobreDado.Codigo());

        Result result = await cenario.DefinirAsync(Comando(processo.Id, PredicadoDoDado("DADO_INEXISTENTE", "IGUAL", "S")));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("PredicadoDnf.DadoDesconhecido");
    }

    [Fact(DisplayName = "Handle com DESEMPATE_CONDICAO_SOBRE_DADO incompleto recusa")]
    public async Task Handle_PredicadoDadoIncompleto_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso("PSE 2026", TiposDeProcessoDeTeste.EducacaoDoCampo);
        CenarioDosCriteriosDeDesempate cenario = Com(processo).ComRegra(RegraDeDesempate.CondicaoSobreDado.Codigo());

        Result result = await cenario.DefinirAsync(Comando(processo.Id, PredicadoDoDado("PROFESSOR_RURAL", null, null)));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("CriterioDesempate.PredicadoDadoIncompleto");
    }
}

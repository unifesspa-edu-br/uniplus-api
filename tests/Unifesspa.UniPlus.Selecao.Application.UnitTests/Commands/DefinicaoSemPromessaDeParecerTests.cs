namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>
/// A fase e a etapa não declaram mais se prometem parecer individual: a definição do cronograma e a das etapas são aceitas
/// e gravadas sem esse campo.
/// </summary>
public sealed class DefinicaoSemPromessaDeParecerTests
{
    [Fact(DisplayName = "A definição do cronograma sem a promessa de parecer não é recusada e a fase é gravada")]
    public async Task DefinirCronograma_SemPromessaDeParecer_Grava()
    {
        CenarioDoCronogramaDeFases cenario =
            CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(FasesDoCronogramaDeTeste.TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(FasesDoCronogramaDeTeste.FaseCanonicaDoResultadoFinal()) with { Ordem = 1 };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Errors.Should().BeEmpty();
        cenario.Processo.CronogramaFases.Should().ContainSingle();
    }

    [Fact(DisplayName = "A definição das etapas sem a promessa de parecer não é recusada e as etapas são gravadas")]
    public async Task DefinirEtapas_SemPromessaDeParecer_Grava()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(
            processo,
            null,
            EtapaInput("Prova Objetiva", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1),
            EtapaInput("Redação", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 2));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Errors.Should().BeEmpty();
        processo.Etapas.OrderBy(static e => e.Ordem).Select(static e => e.Nome).Should().Equal("Prova Objetiva", "Redação");
    }
}

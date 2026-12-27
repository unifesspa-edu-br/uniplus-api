namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class CausaDoImpedimentoDaNotaTests
{
    [Fact]
    public void De_ConflitoDoInep_IndicaConflito() =>
        CausaDoImpedimentoDaNota.De(new DomainError(JulgamentoDeRecursoErrorCodes.ConflitoDoInep, "Conflito."))
            .Should().Be(CausaDaDecisaoPorAplicar.ConflitoDoInep);

    [Fact]
    public void De_OutroImpedimento_IndicaConfiguracaoIndisponivel() =>
        CausaDoImpedimentoDaNota.De(new DomainError("outro", "Indisponível."))
            .Should().Be(CausaDaDecisaoPorAplicar.ConfiguracaoIndisponivel);
}

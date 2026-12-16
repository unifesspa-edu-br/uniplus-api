namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class AnaliseDocumentalDeTeste
{
    public static IReadOnlyList<MotivoEscolhidoComOrigem> Declarar(ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases[0];
        FaseCronograma alterada = FaseComTiposDeDecisaoBuilder.Reconstituir(fase,
            [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo()), TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]);
        processo.DefinirCronogramaFases([alterada], [], new([])).IsSuccess.Should().BeTrue();
        return MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo);
    }

    public static CenarioDeRetificacaoPublicada Publicar(ProcessoSeletivo processo)
    {
        Declarar(processo);
        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
    }
}

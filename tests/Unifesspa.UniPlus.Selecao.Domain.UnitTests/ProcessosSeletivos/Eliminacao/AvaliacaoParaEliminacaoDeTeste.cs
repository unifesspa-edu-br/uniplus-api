namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal static class AvaliacaoParaEliminacaoDeTeste
{
    internal static AvaliacaoParaEliminacao ComAreas(params AreaDaAvaliacao[] areas) => new(areas, null, []);

    internal static AvaliacaoParaEliminacao SemResultado() => new([], EvidenciaDoRetornoDoInep.SemResultado(2025), []);
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ApoioDaColetaComCalculos
{
    internal static ColetaDeclarada ComCalculos(ConfiguracaoDeclarada original, params ConfiguracaoDerivacaoDado[] calculos) =>
        new(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, calculos, original.Coleta.ReferenciaTemporalDados);
}

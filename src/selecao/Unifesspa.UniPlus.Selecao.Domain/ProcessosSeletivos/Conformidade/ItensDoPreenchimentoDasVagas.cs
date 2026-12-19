namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ItensDoPreenchimentoDasVagas
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros) =>
        [.. CausasDoPreenchimentoDasVagas.Causas(configuracao, cadastros)
            .Select(causa => new ItemConformidade($"{causa.Error.Code}:{causa.Field}", DimensaoConformidade.PreenchimentoDasVagas,
                causa.Error.Message, false))];
}

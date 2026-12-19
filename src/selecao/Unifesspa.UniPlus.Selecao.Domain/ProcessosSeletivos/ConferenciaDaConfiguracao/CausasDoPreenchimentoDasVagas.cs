namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CausasDoPreenchimentoDasVagas
{
    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros)
    {
        PreenchimentoDasVagas? preenchimento = configuracao.Vagas.Preenchimento;
        if (preenchimento is null) return [];
        return CausasDaRecusa.ComPrefixo(RegrasDoPreenchimentoDasVagas.ConferirCoerencia(
            preenchimento.ItensAceitos(), configuracao.Vagas.DistribuicaoVagas,
            Resolver(preenchimento.RegraDeOcupacao, cadastros), Resolver(preenchimento.RegraDoQuadro, cadastros)),
            "preenchimentoDasVagas.");
    }

    private static RegraDoCatalogoCitada? Resolver(ReferenciaRegra referencia, CadastrosDaConfiguracao cadastros) =>
        cadastros.Regras.TryGetValue((referencia.Codigo, referencia.Versao), out RegraDoCatalogoCitada? regra)
        && string.Equals(referencia.Hash, regra.Referencia.Hash, StringComparison.Ordinal) ? regra : null;
}

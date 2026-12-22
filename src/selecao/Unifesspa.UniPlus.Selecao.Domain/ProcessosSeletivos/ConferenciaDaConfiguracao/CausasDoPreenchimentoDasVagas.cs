namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CausasDoPreenchimentoDasVagas
{
    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, DeclaracoesMantidasAusentes? ausentes = null, PresencaDaRegraDoMomento? momentoEnviado = null)
    {
        PreenchimentoDasVagas? preenchimento = configuracao.Vagas.Preenchimento;
        if (preenchimento is null && momentoEnviado is null) return configuracao.Vagas.HaVagasOfertadas ? [new("preenchimentoDasVagas", RegrasDoPreenchimentoDasVagas.PreenchimentoNaoDeclarado())] : [];
        List<FieldError> causas = [.. CausasDoMomento(configuracao, ausentes, momentoEnviado)];
        if (preenchimento is null) return causas;
        causas.AddRange(CausasDaRecusa.ComPrefixo(RegrasDoPreenchimentoDasVagas.ConferirCoerencia(
            preenchimento.ItensAceitos(), configuracao.Vagas.DistribuicaoVagas,
            Resolver(preenchimento.RegraDeOcupacao, cadastros), Resolver(preenchimento.RegraDoQuadro, cadastros)),
            "preenchimentoDasVagas."));
        return causas;
    }

    internal static IReadOnlyList<FieldError> CausasDoMomento(ConfiguracaoDeclarada configuracao, DeclaracoesMantidasAusentes? ausentes, PresencaDaRegraDoMomento? momentoEnviado)
    {
        PreenchimentoDasVagas? preenchimento = configuracao.Vagas.Preenchimento;
        if (preenchimento is null && momentoEnviado is null) return [];
        return FaltaRegraDoMomento(preenchimento, momentoEnviado) && ausentes?.RegraDoMomentoDoRemanejamento != true
            ? [new("preenchimentoDasVagas.regraDoMomentoDoRemanejamento", new DomainError(
                PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria,
                "Escolha no catálogo a regra que indica quando as vagas sem candidato serão remanejadas."))] : [];
    }

    private static bool FaltaRegraDoMomento(PreenchimentoDasVagas? preenchimento, PresencaDaRegraDoMomento? momentoEnviado) =>
        momentoEnviado is null ? preenchimento?.RegraDoMomento is null : momentoEnviado == PresencaDaRegraDoMomento.Ausente;

    private static RegraDoCatalogoCitada? Resolver(ReferenciaRegra referencia, CadastrosDaConfiguracao cadastros) =>
        ConferenciaDasReferenciasDeRegra.Vigente(referencia, cadastros.Regras);
}

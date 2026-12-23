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
        causas.AddRange(CombinacaoRecusada(configuracao, preenchimento, cadastros));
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

    // A regra que falta, ou que o catálogo não confirma, já tem recusa própria: a combinação só se julga com as duas confirmadas.
    // O bloco que a leitura do documento recusou deixa no processo a regra anterior, que ninguém enviou: também não se julga com ela.
    private static IEnumerable<FieldError> CombinacaoRecusada(
        ConfiguracaoDeclarada configuracao, PreenchimentoDasVagas preenchimento, CadastrosDaConfiguracao cadastros)
    {
        if (configuracao.Origem.TemParteRecusadaEm("classificacao") || configuracao.Origem.TemParteRecusadaEm("preenchimentoDasVagas")) return [];
        if (configuracao.Avaliacao.Classificacao is not { } classificacao || Resolver(classificacao.RegraOrdemAlocacao, cadastros) is not { } alocacao) return [];
        if (preenchimento.RegraDoMomento is null || Resolver(preenchimento.RegraDoMomento, cadastros) is not { } momento) return [];
        return CombinacaoDaAlocacaoComOMomento.Aceita(alocacao.Referencia, momento.Referencia) ? [] :
            [new("preenchimentoDasVagas.regraDoMomentoDoRemanejamento", new DomainError(
                PreenchimentoDasVagasErrorCodes.AlocacaoNaoCombinaComOMomento,
                "A regra de ordem de alocação da classificação e a regra do momento do remanejamento não valem juntas. Escolha no catálogo uma versão da ordem de alocação e um momento que combinem."))];
    }

    private static bool FaltaRegraDoMomento(PreenchimentoDasVagas? preenchimento, PresencaDaRegraDoMomento? momentoEnviado) =>
        momentoEnviado is null ? preenchimento?.RegraDoMomento is null : momentoEnviado == PresencaDaRegraDoMomento.Ausente;

    private static RegraDoCatalogoCitada? Resolver(ReferenciaRegra referencia, CadastrosDaConfiguracao cadastros) =>
        ConferenciaDasReferenciasDeRegra.Vigente(referencia, cadastros.Regras);
}

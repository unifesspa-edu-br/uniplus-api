namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Recusas das condições da retificação sobre a configuração publicada (UNI-REQ-0211, UNI-REQ-0106).
/// </summary>
internal static class ErrosDasCondicoesDaRetificacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. MapeamentosDasAlteracoes(),
        .. MapeamentosDeFase(),
        new(RetificacaoErrorCodes.InicioDeFaseIniciadaAlterado, Recusa("inicio_de_fase_iniciada_alterado", "O início de uma fase que já começou não muda")),
        new(RetificacaoErrorCodes.InicioDeEtapaIniciadaAlterado, Recusa("inicio_de_etapa_iniciada_alterado", "O início de uma etapa que já começou não muda")),
        new(RetificacaoErrorCodes.TerminoDaInscricaoAntecipado, Recusa("termino_da_inscricao_antecipado", "O término das inscrições não é antecipado")),
        new(RetificacaoErrorCodes.TerminoDeFaseEmAndamentoAntecipado, Recusa("termino_de_fase_em_andamento_antecipado", "O término de uma fase em andamento não é antecipado")),
        new(RetificacaoErrorCodes.ProrrogacaoComFasePosteriorIniciada, Recusa("prorrogacao_com_fase_posterior_iniciada", "A fase concluída não é prorrogada depois que uma fase posterior começou")),
        new(RetificacaoErrorCodes.PeriodoDeIsencaoReduzido, Recusa("periodo_de_isencao_reduzido", "O período de isenção da taxa não se reduz")),
        new(RetificacaoErrorCodes.FaseNovaJaIniciada, Recusa("fase_nova_ja_iniciada", "A fase nova precisa começar depois do momento da retificação")),
        new(RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, Recusa("etapa_nova_em_fase_iniciada", "A etapa não pode entrar nem mudar para uma fase que já começou")),
        .. MapeamentosDeBanca(),
        new(RetificacaoErrorCodes.PeriodoDeIsencaoEncerradoReaberto, Recusa("periodo_de_isencao_encerrado_reaberto", "O período de isenção da taxa já encerrado não reabre")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDasAlteracoes() =>
    [
        new(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, Recusa("alteracao_ainda_nao_aceita", $"A retificação aceita {AlteracoesAceitasNaRetificacao.ListaDasAlteracoesAceitas}")),
        new(RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda, Recusa("preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda", "O preenchimento das vagas não muda depois que o resultado da classificação foi publicado")),
        new(RetificacaoErrorCodes.OrdemDeAlocacaoComResultadoDaClassificacaoNaoMuda, Recusa("ordem_de_alocacao_com_resultado_da_classificacao_nao_muda", "A ordem de alocação não muda depois que o resultado da classificação foi publicado")),
        new(RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento, Recusa("prazo_vencido_ainda_em_encerramento", "O prazo vencido de um formulário só muda depois de encerrado em todas as inscrições")),
        new(RetificacaoErrorCodes.RemanejamentoPublicadoAlterado, Recusa("remanejamento_publicado_alterado", "Remanejamento publicado alterado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDeFase() =>
    [
        new(RetificacaoErrorCodes.FaseEmAndamentoAlterada, Recusa("fase_em_andamento_alterada", "Esta configuração não muda numa fase que já começou")),
        new(RetificacaoErrorCodes.FaseConcluidaAlterada, Recusa("fase_concluida_alterada", "Esta alteração não é aceita numa fase concluída")),
        new(RetificacaoErrorCodes.ItemExecutadoComAssinaturaAlterada, Recusa("item_executado_com_assinatura_alterada", "A lista de assinantes não muda depois que um item atingido foi publicado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDeBanca() =>
    [
        new(RetificacaoErrorCodes.BancaNovaEmFaseConcluida, Recusa("banca_nova_em_fase_concluida", "Banca nova em fase já concluída")),
        new(RetificacaoErrorCodes.BancaComDesignacaoNaoSai, Recusa("banca_com_designacao_nao_sai", "A banca tem designação de pessoa e não pode ser retirada.")),
        new(RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, Recusa("banca_com_ato_praticado_nao_sai", "A banca já praticou ato e não pode ser retirada.")),
        new(RetificacaoErrorCodes.BancaComPessoasNaPortariaNaoSai, Recusa("banca_com_pessoas_na_portaria_nao_sai", "A análise da banca tem pessoas numa portaria, e a banca não pode ser retirada.")),
    ];

    private static DomainErrorMapping Recusa(string codigo, string titulo) =>
        new(StatusCodes.Status422UnprocessableEntity, $"uniplus.selecao.retificacao.{codigo}", titulo);
}

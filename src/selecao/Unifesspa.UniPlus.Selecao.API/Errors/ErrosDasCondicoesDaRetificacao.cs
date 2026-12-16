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
        new(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, Recusa("alteracao_ainda_nao_aceita", "A retificação aceita mudanças no início e no fim de fases e etapas, exigências de documento, fases e etapas novas com seus motivos, motivos em fase ou etapa cuja avaliação não começou, bancas novas, composição, modo de decisão, itens de conferência e declaração de impedimento de quem avaliou de bancas mantidas em fase não iniciada, banca responsável de item de publicação prevista em fase não iniciada e sem publicação do item, inclusão de formulário ao fim, retirada de formulário facultativo e mudança de formulário facultativo para obrigatório, a opção de enviar com o cadastro em análise em formulário de fase não concluída e manifestação de interesse")),
        new(RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento, Recusa("prazo_vencido_ainda_em_encerramento", "O prazo vencido de um formulário só muda depois de encerrado em todas as inscrições")),
        .. MapeamentosDeFase(),
        new(RetificacaoErrorCodes.InicioDeFaseIniciadaAlterado, Recusa("inicio_de_fase_iniciada_alterado", "O início de uma fase que já começou não muda")),
        new(RetificacaoErrorCodes.InicioDeEtapaIniciadaAlterado, Recusa("inicio_de_etapa_iniciada_alterado", "O início de uma etapa que já começou não muda")),
        new(RetificacaoErrorCodes.TerminoDaInscricaoAntecipado, Recusa("termino_da_inscricao_antecipado", "O término das inscrições não é antecipado")),
        new(RetificacaoErrorCodes.TerminoDeFaseEmAndamentoAntecipado, Recusa("termino_de_fase_em_andamento_antecipado", "O término de uma fase em andamento não é antecipado")),
        new(RetificacaoErrorCodes.ProrrogacaoComFasePosteriorIniciada, Recusa("prorrogacao_com_fase_posterior_iniciada", "A fase concluída não é prorrogada depois que uma fase posterior começou")),
        new(RetificacaoErrorCodes.PeriodoDeIsencaoReduzido, Recusa("periodo_de_isencao_reduzido", "O período de isenção da taxa não se reduz")),
        new(RetificacaoErrorCodes.FaseNovaJaIniciada, Recusa("fase_nova_ja_iniciada", "A fase nova precisa começar depois do momento da retificação")),
        new(RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, Recusa("etapa_nova_em_fase_iniciada", "A etapa nova não pode entrar numa fase que já começou")),
        .. MapeamentosDeBanca(),
        new(RetificacaoErrorCodes.PeriodoDeIsencaoEncerradoReaberto, Recusa("periodo_de_isencao_encerrado_reaberto", "O período de isenção da taxa já encerrado não reabre")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDeFase() =>
    [
        new(RetificacaoErrorCodes.FaseEmAndamentoAlterada, Recusa("fase_em_andamento_alterada", "Esta configuração não muda numa fase que já começou")),
        new(RetificacaoErrorCodes.FaseConcluidaAlterada, Recusa("fase_concluida_alterada", "Esta alteração não é aceita numa fase concluída")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDeBanca() =>
    [
        new(RetificacaoErrorCodes.BancaNovaEmFaseConcluida, Recusa("banca_nova_em_fase_concluida", "Banca nova em fase já concluída")),
        new(RetificacaoErrorCodes.BancaComVinculoOperacionalNaoSai, Recusa("banca_com_vinculo_operacional_nao_sai", "Banca com vínculo operacional não pode ser retirada")),
    ];

    private static DomainErrorMapping Recusa(string codigo, string titulo) =>
        new(StatusCodes.Status422UnprocessableEntity, $"uniplus.selecao.retificacao.{codigo}", titulo);
}

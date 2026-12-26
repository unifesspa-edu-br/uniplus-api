namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do parecer da banca sobre os documentos de um cadastro, da lista de conferência e da devolução.</summary>
internal static class ErrosDoParecerDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DosDocumentos(),
        .. DoParecerInteiro(),
        .. DaConferencia(),
        .. DaSituacaoDoCadastro(),
        .. DaVersaoDoCadastro(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosDocumentos() =>
    [
        new(ParecerDaBancaErrorCodes.ItemDesconhecido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_desconhecido", "Documento que não está em análise")),
        new(ParecerDaBancaErrorCodes.ItemRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_repetido", "Documento informado mais de uma vez")),
        new(ParecerDaBancaErrorCodes.ResultadoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.resultado_invalido", "Resultado do documento inválido")),
        new(ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_aceito_com_fundamentacao", "Documento aceito não leva motivo próprio")),
        new(ParecerDaBancaErrorCodes.AceiteSemDocumento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.aceite_sem_documento", "Documento obrigatório que não foi enviado")),
        new(ParecerDaBancaErrorCodes.ItemDoEditalRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_do_edital_repetido", "Item do edital repetido")),
        new(ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.itens_do_edital_nao_admitidos", "Itens do edital não admitidos")),
        new(ParecerDaBancaErrorCodes.DataNaoExigida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.data_nao_exigida", "Data que a exigência não pede")),
        new(ParecerDaBancaErrorCodes.ItemSemDecisao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_sem_decisao", "Falta decidir um documento")),
        new(ParecerDaBancaErrorCodes.ItemSemAcesso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_sem_acesso", "Você não pode abrir um dos documentos")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoParecerInteiro() =>
    [
        new(ParecerDaBancaErrorCodes.MotivoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.motivo_invalido", "Motivo não disponível para esta decisão")),
        new(ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.parecer_da_banca.aceite_com_exigencia_nao_atendida", "O texto do aceite não cabe neste parecer")),
        new(ParecerDaBancaErrorCodes.Repetido, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.parecer_da_banca.repetido", "O parecer é igual ao que já está registrado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConferencia() =>
    [
        new(ConferenciaDaBancaErrorCodes.ListaAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.lista_acima_do_limite", "Lista de conferência com itens demais")),
        new(ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.marcacao_nao_se_aplica", "Item de conferência que não cabe a este cadastro")),
        new(ConferenciaDaBancaErrorCodes.SomenteNaPreAnalise, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.somente_na_pre_analise", "Só a pré-análise faz este registro")),
        new(ConferenciaDaBancaErrorCodes.MarcacaoRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.marcacao_repetida", "Item de conferência marcado mais de uma vez")),
        new(ConferenciaDaBancaErrorCodes.RespostaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.resposta_invalida", "Resposta da conferência inválida")),
        new(ConferenciaDaBancaErrorCodes.ItemSemMarcacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_da_banca.item_sem_marcacao", "Falta marcar um item de conferência")),
        new(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.conferencia_da_banca.alterada_em_outra_aba", "A lista de conferência mudou em outra aba")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaSituacaoDoCadastro() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.resultado_publicado", "O resultado desta chamada já foi publicado")),
        new(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.envio_em_andamento", "O período de envio ainda não terminou")),
        new(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.nao_atribuida_a_voce", "O cadastro não está com você")),
        new(AvaliacaoDaConvocacaoErrorCodes.SemEnvio, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.sem_envio", "O convocado não enviou os documentos")),
        new(AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.sem_item_a_decidir", "O cadastro não tem documento a decidir")),
        new(AvaliacaoDaConvocacaoErrorCodes.JaConcluida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.ja_concluida", "O cadastro já tem parecer")),
        new(AvaliacaoDaConvocacaoErrorCodes.JaTemVoto, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.ja_tem_voto", "Já há voto sobre esta pessoa")),
        new(AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.falta_registrada", "A pessoa tem falta registrada")),
        new(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.nao_concluida", "O cadastro ainda não tem parecer")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaVersaoDoCadastro() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoRequerida, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.avaliacao.precondicao_requerida", "Falta informar a versão do cadastro")),
        new(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.avaliacao.precondicao_falhou", "O cadastro mudou depois que você o abriu")),
    ];
}

namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas da agenda das sessões das bancas.</summary>
internal static class ErrosDaSessaoDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DaSessaoJaMarcada(),
        .. DosDadosDaSessao(),
        .. DosParticipantes(),
        .. DasPresencas(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaSessaoJaMarcada() =>
    [
        new(SessaoDaBancaErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.sessao_da_banca.nao_encontrada", "Sessão não encontrada")),
        new(SessaoDaBancaErrorCodes.PrecondicaoRequerida, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.sessao_da_banca.precondicao_requerida", "Não foi possível conferir se a sessão está atualizada")),
        new(SessaoDaBancaErrorCodes.PrecondicaoFalhou, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.sessao_da_banca.precondicao_falhou", "A sessão foi alterada depois que você a abriu")),
        new(SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa, new DomainErrorMapping(StatusCodes.Status409Conflict, SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa, "Uma das sessões foi alterada depois que você abriu a lista")),
        new(SessaoDaBancaErrorCodes.JaIniciada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.ja_iniciada", "A sessão já começou ou já terminou")),
        new(SessaoDaBancaErrorCodes.SemAlteracao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.sem_alteracao", "Nenhum dado da sessão mudou")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosDadosDaSessao() =>
    [
        new(SessaoDaBancaErrorCodes.PeriodoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.periodo_invalido", "Data ou horário da sessão inválido")),
        new(SessaoDaBancaErrorCodes.AntesDoDiaPermitido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.antes_do_dia_permitido", "Sessão antes do dia permitido")),
        new(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.banca_incompleta_no_horario", "Banca incompleta no horário")),
        new(SessaoDaBancaErrorCodes.FormaNaoDeclarada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.forma_nao_declarada", "A banca não declara a forma da sessão")),
        new(SessaoDaBancaErrorCodes.AcessoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.acesso_invalido", "Local ou link da sala inválido")),
        new(SessaoDaBancaErrorCodes.LinksDaMesmaSala, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.links_da_mesma_sala", "Os dois links levam à mesma sala")),
        new(SessaoDaBancaErrorCodes.SalaAindaEmCriacao, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.sala_ainda_em_criacao", "Link de reserva ainda não permitido")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosParticipantes() =>
    [
        new(SessaoDaBancaErrorCodes.ParticipanteForaDaChamada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.participante_fora_da_chamada", "Pessoa de outra banca ou de outra chamada")),
        new(SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.videoconferencia_com_varias_pessoas", "Videoconferência com mais de uma pessoa")),
        new(SessaoDaBancaErrorCodes.ParticipacaoMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.participacao_mudou", "A participação da pessoa mudou")),
        new(SessaoDaBancaErrorCodes.ParticipanteIndisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.participante_indisponivel", "A pessoa não pode mudar de sessão agora")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasPresencas() =>
    [
        new(SessaoDaBancaErrorCodes.AindaNaoComecou, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.ainda_nao_comecou", "A sessão ainda não começou")),
        new(SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.falta_antes_da_tolerancia", "A tolerância de atraso ainda não terminou")),
        new(SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.motivo_da_falta_invalido", "Motivo da falta inválido")),
        new(SessaoDaBancaErrorCodes.PresencaSemAlteracao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.presenca_sem_alteracao", "O registro da pessoa não mudou")),
        new(SessaoDaBancaErrorCodes.RemarcacaoImpedida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.sessao_da_banca.remarcacao_impedida", "A pessoa não pode ser remarcada")),
        new(SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.sessao_da_banca.motivo_da_remarcacao_invalido", "Motivo da remarcação inválido")),
    ];
}

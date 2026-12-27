namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class ErrosDoRecursoApresentado
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() => [.. DaConsultaEDaAlteracao(), .. DaApresentacao()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConsultaEDaAlteracao() =>
    [
        new(RecursoErrorCodes.PrazoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, RecursoErrorCodes.PrazoNaoEncontrado, "Prazo de recurso não encontrado")),
        new(RecursoErrorCodes.NaoApresentado, new DomainErrorMapping(StatusCodes.Status404NotFound, RecursoErrorCodes.NaoApresentado, "Recurso não apresentado")),
        new(RecursoErrorCodes.VersaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, RecursoErrorCodes.VersaoNaoEncontrada, "Versão do recurso não encontrada")),
        new(RecursoErrorCodes.JaApresentado, new DomainErrorMapping(StatusCodes.Status409Conflict, RecursoErrorCodes.JaApresentado, "Recurso já apresentado")),
        new(RecursoErrorCodes.ConflitoDeConcorrencia, new DomainErrorMapping(StatusCodes.Status409Conflict, RecursoErrorCodes.ConflitoDeConcorrencia, "O recurso foi gravado por outro envio", RetryableConflict: true)),
        new(RecursoErrorCodes.DocumentoEmVerificacao, new DomainErrorMapping(StatusCodes.Status409Conflict, RecursoErrorCodes.DocumentoEmVerificacao, "O arquivo ainda está em verificação", RetryableConflict: true)),
        new(RecursoErrorCodes.PrecondicaoRequerida, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, RecursoErrorCodes.PrecondicaoRequerida, "Não foi possível conferir se o recurso está atualizado")),
        new(RecursoErrorCodes.PrecondicaoFalhou, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, RecursoErrorCodes.PrecondicaoFalhou, "O recurso foi alterado depois que você o abriu")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaApresentacao() =>
    [
        new(RecursoErrorCodes.ForaDoPrazo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.ForaDoPrazo, "O prazo do recurso terminou")),
        new(RecursoErrorCodes.ResultadoAindaNaoDisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.ResultadoAindaNaoDisponivel, "Ainda não é possível recorrer pelo sistema")),
        new(RecursoErrorCodes.NaoParticipouDoResultado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.NaoParticipouDoResultado, "Você não participou deste resultado")),
        new(RecursoErrorCodes.ResultadoNaoDesfavoravel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.ResultadoNaoDesfavoravel, "Este resultado não admite o seu recurso")),
        new(RecursoErrorCodes.SemDecisaoContestada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.SemDecisaoContestada, "Escolha o que você quer contestar")),
        new(RecursoErrorCodes.DecisaoRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.DecisaoRepetida, "Decisão informada mais de uma vez")),
        new(RecursoErrorCodes.DecisaoNaoContestavel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.DecisaoNaoContestavel, "Decisão que não pode ser contestada")),
        new(RecursoErrorCodes.DecisaoRetirada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.DecisaoRetirada, "A decisão contestada não pode ser retirada")),
        new(RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado, "Documento não aceito sem novo anexo")),
        new(RecursoErrorCodes.SemJustificativa, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, RecursoErrorCodes.SemJustificativa, "Recurso sem justificativa")),
    ];
}

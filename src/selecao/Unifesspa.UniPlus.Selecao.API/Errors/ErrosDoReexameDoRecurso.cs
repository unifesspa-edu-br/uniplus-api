namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class ErrosDoReexameDoRecurso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ReexameDoRecursoErrorCodes.NaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, ReexameDoRecursoErrorCodes.NaoEncontrado, "Reexame não encontrado")),
        new(ReexameDoRecursoErrorCodes.JaConcluido, new DomainErrorMapping(StatusCodes.Status409Conflict, ReexameDoRecursoErrorCodes.JaConcluido, "Reexame já concluído")),
        new(ReexameDoRecursoErrorCodes.ArquivoEmVerificacao, new DomainErrorMapping(StatusCodes.Status409Conflict, ReexameDoRecursoErrorCodes.ArquivoEmVerificacao, "O arquivo ainda está em verificação", RetryableConflict: true)),
    ];
}

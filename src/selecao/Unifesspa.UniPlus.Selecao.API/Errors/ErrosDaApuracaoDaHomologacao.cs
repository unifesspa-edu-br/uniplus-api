namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDaApuracaoDaHomologacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.apuracao_da_homologacao.numero_nao_consultavel",
            "Consulta por número de inscrição não permitida")),
    ];
}

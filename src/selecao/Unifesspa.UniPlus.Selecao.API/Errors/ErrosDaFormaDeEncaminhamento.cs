namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDaFormaDeEncaminhamento
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(FormaDeEncaminhamentoErrorCodes.RevisaoNaoInformada, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.forma_de_encaminhamento.revisao_nao_informada", "Não foi possível conferir se o modo de distribuição das pessoas está atualizado")),
        new(FormaDeEncaminhamentoErrorCodes.NaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.forma_de_encaminhamento.nao_se_aplica", "Esta análise não aceita modo de distribuição das pessoas")),
        new(FormaDeEncaminhamentoErrorCodes.Invalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.forma_de_encaminhamento.invalida", "Modo de distribuição das pessoas inválido")),
        new(FormaDeEncaminhamentoErrorCodes.Desatualizada, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.forma_de_encaminhamento.desatualizada", "O modo de distribuição das pessoas foi alterado depois que você o abriu")),
    ];
}

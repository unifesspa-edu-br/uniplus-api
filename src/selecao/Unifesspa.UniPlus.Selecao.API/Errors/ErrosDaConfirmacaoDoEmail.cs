namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Domain.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

internal static class ErrosDaConfirmacaoDoEmail
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ConfirmacaoDoEmailErrorCodes.Indisponivel, new DomainErrorMapping(StatusCodes.Status503ServiceUnavailable, "uniplus.selecao.confirmacao_do_email.indisponivel", "Confirmação do endereço indisponível")),
        new(ConfirmacaoDoEmailErrorCodes.CampoNaoPedido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.confirmacao_do_email.campo_nao_pedido", "O formulário não pede o endereço")),
        new(ConfirmacaoDoEmailErrorCodes.CodigoIncorreto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.confirmacao_do_email.codigo_incorreto", "Código incorreto")),
        new(ConfirmacaoDoEmailErrorCodes.CodigoVencido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.confirmacao_do_email.codigo_vencido", "Código vencido")),
        new(ConfirmacaoDoEmailErrorCodes.TentativasEsgotadas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.confirmacao_do_email.tentativas_esgotadas", "Tentativas esgotadas")),
        new(ConfirmacaoDoEmailErrorCodes.AguardeParaNovoCodigo, new DomainErrorMapping(StatusCodes.Status429TooManyRequests, "uniplus.selecao.confirmacao_do_email.aguarde_para_novo_codigo", "Aguarde para pedir um novo código")),
    ];
}

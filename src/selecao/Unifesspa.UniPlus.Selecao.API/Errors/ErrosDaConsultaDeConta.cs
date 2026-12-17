namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

internal static class ErrosDaConsultaDeConta
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ConsultaDeContaErrorCodes.ContaNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.banca.conta_nao_encontrada", "Conta não encontrada")),
        new(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido, new DomainErrorMapping(StatusCodes.Status429TooManyRequests, "uniplus.selecao.banca.limite_de_consultas_excedido", "Limite de consultas atingido")),
    ];
}

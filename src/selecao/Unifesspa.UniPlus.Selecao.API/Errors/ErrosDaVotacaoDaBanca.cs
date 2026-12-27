namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>Recusas do voto, da contagem e do parecer da banca que decide por votação.</summary>
internal static class ErrosDaVotacaoDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() => [.. DoVoto(), .. DaContagem()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoVoto() =>
    [
        Mapeamento(VotacaoDaBancaErrorCodes.SentidoInvalido, StatusCodes.Status422UnprocessableEntity, "Sentido do voto inválido"),
        Mapeamento(VotacaoDaBancaErrorCodes.SemLugar, StatusCodes.Status422UnprocessableEntity, "Você não vota nesta banca"),
        Mapeamento(VotacaoDaBancaErrorCodes.LugarJaVotou, StatusCodes.Status409Conflict, "O voto deste lugar já foi registrado"),
        Mapeamento(VotacaoDaBancaErrorCodes.VotoRepetido, StatusCodes.Status409Conflict, "O voto é igual ao já registrado"),
        Mapeamento(VotacaoDaBancaErrorCodes.NumeroEncerrado, StatusCodes.Status409Conflict, "A votação informada não está valendo"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaContagem() =>
    [
        Mapeamento(VotacaoDaBancaErrorCodes.FaltamVotos, StatusCodes.Status422UnprocessableEntity, "Faltam votos para encerrar"),
        Mapeamento(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar, StatusCodes.Status422UnprocessableEntity, "A votação ainda não pode ser encerrada"),
        Mapeamento(VotacaoDaBancaErrorCodes.DesignacaoIncompleta, StatusCodes.Status422UnprocessableEntity, "Faltam titulares na banca"),
        Mapeamento(VotacaoDaBancaErrorCodes.EmCurso, StatusCodes.Status409Conflict, "A votação ainda está aberta"),
    ];

    // O código do domínio já é o que a resposta leva.
    private static KeyValuePair<string, DomainErrorMapping> Mapeamento(string codigo, int status, string titulo) =>
        new(codigo, new DomainErrorMapping(status, codigo, titulo));
}

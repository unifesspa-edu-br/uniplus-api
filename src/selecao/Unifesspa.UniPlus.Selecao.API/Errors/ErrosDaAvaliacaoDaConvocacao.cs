namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas dos cadastros que a banca recebeu para avaliar.</summary>
internal static class ErrosDaAvaliacaoDaConvocacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.avaliacao.nao_encontrada", "Cadastro não encontrado")),
        new(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.ja_atribuida", "Cadastro já atribuído")),
        new(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.limite_atingido", "Limite de cadastros atingido")),
    ];
}

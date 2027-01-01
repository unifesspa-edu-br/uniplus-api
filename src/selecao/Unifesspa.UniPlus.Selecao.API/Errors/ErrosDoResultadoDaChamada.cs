namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do resultado preliminar consolidado por chamada.</summary>
internal static class ErrosDoResultadoDaChamada
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ResultadoDaChamadaErrorCodes.NaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.resultado_da_chamada.nao_encontrado", "Resultado não encontrado")),
        Recusa(ResultadoDaChamadaErrorCodes.CorrecaoNaoDisponivel, "correcao_nao_disponivel", "O resultado já foi publicado"),
        Recusa(ResultadoDaChamadaErrorCodes.EnvioEmAberto, "envio_em_aberto", "O prazo de envio não terminou"),
        Recusa(ResultadoDaChamadaErrorCodes.EncaminhamentoPendente, "encaminhamento_pendente", "Há convocados sem banca"),
        Recusa(ResultadoDaChamadaErrorCodes.AvaliacaoPendente, "avaliacao_pendente", "Faltam avaliações"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Recusa(string codigo, string publico, string titulo) =>
        new(codigo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, $"uniplus.selecao.resultado_da_chamada.{publico}", titulo));
}

namespace Unifesspa.UniPlus.Selecao.API.Http;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O <c>If-Match</c> das operações sobre um cadastro da banca, conferido antes de ler o pedido: cabeçalho malformado é 400 e
/// ausente é 428, nessa ordem. Se o ETag é o do cadastro atual quem decide é a conferência sob os bloqueios.
/// </summary>
internal static class PrecondicaoDaAvaliacao
{
    public static Result<PrecondicaoIfMatch> Exigir(string? ifMatch)
    {
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao;
        }

        Result exigida = RevisaoDoCadastro.ExigirPrecondicao(precondicao.Value!);
        return exigida.IsFailure
            ? Result<PrecondicaoIfMatch>.ValidationFailure(exigida.Errors)
            : precondicao;
    }
}

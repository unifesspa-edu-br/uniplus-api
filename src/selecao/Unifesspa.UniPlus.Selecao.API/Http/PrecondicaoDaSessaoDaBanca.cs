namespace Unifesspa.UniPlus.Selecao.API.Http;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O <c>If-Match</c> de quem muda uma sessão da banca, conferido antes do comando: o malformado é 400 e o ausente é 428. Se a versão
/// casa, quem decide é o comando, com a sessão bloqueada.
/// </summary>
internal static class PrecondicaoDaSessaoDaBanca
{
    internal static Result<PrecondicaoIfMatch> Exigir(string? ifMatch)
    {
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao;
        }

        Result exigida = SessaoAgendada.ExigirPrecondicao(precondicao.Value!);
        return exigida.IsSuccess ? precondicao : Result<PrecondicaoIfMatch>.Failure(exigida.Error!);
    }
}

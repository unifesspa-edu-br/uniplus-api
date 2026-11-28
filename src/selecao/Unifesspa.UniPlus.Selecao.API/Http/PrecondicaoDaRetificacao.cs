namespace Unifesspa.UniPlus.Selecao.API.Http;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O <c>If-Match</c> da retificação, conferido antes de ler o documento e antes de qualquer validação do pedido: header malformado
/// é 400 e header ausente é 428, nessa ordem. Quem decide se o ETag casa com a versão vigente é a leitura da base, depois da
/// espera pelo bloqueio do processo.
/// </summary>
internal static class PrecondicaoDaRetificacao
{
    public static Result<PrecondicaoIfMatch> Exigir(string? ifMatch)
    {
        Result<PrecondicaoIfMatch> precondicao = IfMatchHeader.Analisar(ifMatch);
        if (precondicao.IsFailure)
        {
            return precondicao;
        }

        Result exigida = TransicoesDaVersao.ExigirPrecondicaoDaRetificacao(precondicao.Value!);
        return exigida.IsFailure
            ? Result<PrecondicaoIfMatch>.ValidationFailure(exigida.Errors)
            : precondicao;
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;

public static class AvaliarFormularioDaConvocacaoQueryHandler
{
    public static async Task<Result<DocumentosDaInscricaoDto>> Handle(
        AvaliarFormularioDaConvocacaoQuery query,
        AcessoAConvocacao acesso,
        PreviaDoFormularioDaConvocacao previa,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(previa);

        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            query.ProcessoSeletivoId, new(query.ConvocacaoId, query.FormularioCodigo), userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result<DocumentosDaInscricaoDto>.Failure(pedido.Error!)
            : await previa.AvaliarAsync(pedido.Value!, query.Request, cancellationToken).ConfigureAwait(false);
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterFormularioDaConvocacaoQueryHandler
{
    public static async Task<Result<FormularioDaConvocacaoDto>> Handle(
        ObterFormularioDaConvocacaoQuery query,
        AcessoAConvocacao acesso,
        AberturaDoFormularioDaConvocacao abertura,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(abertura);

        Result<FormularioDeUmaConvocacao> pedido = await acesso.ObterFormularioAsync(
            query.ProcessoSeletivoId, new(query.ConvocacaoId, query.FormularioCodigo), userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result<FormularioDaConvocacaoDto>.Failure(pedido.Error!)
            : await abertura.AbrirAsync(pedido.Value!, cancellationToken).ConfigureAwait(false);
    }
}

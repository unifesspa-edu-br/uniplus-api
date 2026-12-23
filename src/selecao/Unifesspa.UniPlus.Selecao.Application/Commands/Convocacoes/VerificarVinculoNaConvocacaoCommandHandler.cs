namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

using Wolverine.Attributes;

public static class VerificarVinculoNaConvocacaoCommandHandler
{
    /// <remarks>
    /// <c>[NonTransactional]</c>: a verificação espera outro sistema, e a transação aberta antes dela seguraria uma conexão do
    /// banco por pessoa durante essa espera. A única gravação é uma instrução só, que se confirma sozinha.
    /// </remarks>
    [NonTransactional]
    public static async Task<Result<ConsultaDeVinculoDto>> Handle(
        VerificarVinculoNaConvocacaoCommand command, AcessoAConvocacao acesso, VerificacaoDoVinculoNaConvocacao verificacao,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(verificacao);

        Result<ConvocacaoDeQuemChama> pedido = await acesso.ObterConvocacaoAsync(
            command.ProcessoSeletivoId, command.ConvocacaoId, userContext, "verificar o vínculo com a Unifesspa", cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result<ConsultaDeVinculoDto>.Failure(pedido.Error!)
            : await verificacao.VerificarAsync(pedido.Value!, cancellationToken).ConfigureAwait(false);
    }
}

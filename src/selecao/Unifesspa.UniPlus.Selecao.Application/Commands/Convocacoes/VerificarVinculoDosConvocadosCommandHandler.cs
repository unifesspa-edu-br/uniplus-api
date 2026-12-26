namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Ingresso.Contracts;

using Wolverine.Attributes;

/// <summary>Atende o pedido de verificação dos convocados.</summary>
public static class VerificarVinculoDosConvocadosCommandHandler
{
    /// <remarks>A consulta espera outro sistema; sem transação, não mantém uma conexão do banco durante a espera.
    /// A gravação é uma única instrução que se confirma sozinha.</remarks>
    [NonTransactional]
    public static async Task<Result<VerificacaoDosConvocadosDto>> Handle(VerificarVinculoDosConvocadosCommand command,
        ChamadaAVerificar chamada, VerificacaoDoVinculoDosConvocados verificacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(verificacao);
        Result<ChamadaPublicadaView?> admitida = await chamada.ObterAsync(command, cancellationToken).ConfigureAwait(false);
        if (admitida.IsFailure) return Result<VerificacaoDosConvocadosDto>.Failure(admitida.Error!);
        return admitida.Value is null
            ? Result<VerificacaoDosConvocadosDto>.Success(new(0, 0))
            : await verificacao.VerificarAsync(command, admitida.Value, cancellationToken).ConfigureAwait(false);
    }
}

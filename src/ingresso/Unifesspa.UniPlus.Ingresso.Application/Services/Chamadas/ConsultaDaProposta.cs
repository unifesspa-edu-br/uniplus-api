namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os totais da lista que a próxima chamada teria, sem as pessoas.</summary>
public sealed class ConsultaDaProposta(LeituraDaProposta leitura)
{
    public async Task<Result<PropostaDaChamadaDto>> ObterAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        Result<PropostaLida> lida = await leitura.LerAsync(pedido, cancellationToken).ConfigureAwait(false);

        return lida.IsFailure
            ? Result<PropostaDaChamadaDto>.ValidationFailure(lida.Errors)
            : Result<PropostaDaChamadaDto>.Success(PropostaDaChamadaDto.De(lida.Value!.Proposta));
    }
}

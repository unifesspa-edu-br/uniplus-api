namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Os totais da lista que a próxima chamada teria, sem as pessoas. O acesso à fase já foi decidido por quem chama. A
/// consulta não grava, não trava o processo e não abre transação.
/// </summary>
public sealed class ConsultaDaProposta(
    IFaseNaVersaoVigente fases, IChamadaRepository chamadas, MontagemDaProposta montagem, TimeProvider relogio)
{
    public async Task<Result<PropostaDaChamadaDto>> ObterAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(pedido.ProcessoSeletivoId, pedido.FaseId, agora, cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? Result<PropostaDaChamadaDto>.Failure(fase.Error!)
            : await ProporNaFaseAsync(pedido, fase.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PropostaDaChamadaDto>> ProporNaFaseAsync(
        PedidoDaProposta pedido, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (await chamadas.ExisteNumeroAsync(pedido.ProcessoSeletivoId, fase.Chave, pedido.Numero, cancellationToken)
            .ConfigureAwait(false))
        {
            return Result<PropostaDaChamadaDto>.Failure(ChamadaErrors.NumeroJaUsado());
        }

        Result<PropostaDaChamada> proposta = await montagem
            .MontarAsync(pedido, fase, agora, cancellationToken)
            .ConfigureAwait(false);

        return proposta.IsFailure
            ? Result<PropostaDaChamadaDto>.ValidationFailure(proposta.Errors)
            : Result<PropostaDaChamadaDto>.Success(PropostaDaChamadaDto.De(proposta.Value!));
    }
}

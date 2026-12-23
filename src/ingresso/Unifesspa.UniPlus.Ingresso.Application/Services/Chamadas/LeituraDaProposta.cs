namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Lê a fase e monta a proposta de uma chamada ainda não publicada, com as mesmas recusas para toda consulta dela. O
/// acesso à fase já foi decidido por quem chama. Não grava, não trava o processo e não abre transação.
/// </summary>
public sealed class LeituraDaProposta(
    IFaseNaVersaoVigente fases, IChamadaRepository chamadas, MontagemDaProposta montagem, TimeProvider relogio)
{
    public async Task<Result<PropostaLida>> LerAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(pedido.ProcessoSeletivoId, pedido.FaseId, agora, cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? Result<PropostaLida>.Failure(fase.Error!)
            : await ProporNaFaseAsync(pedido, fase.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PropostaLida>> ProporNaFaseAsync(
        PedidoDaProposta pedido, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (await chamadas.ExisteNumeroAsync(pedido.ProcessoSeletivoId, fase.Chave, pedido.Numero, cancellationToken)
            .ConfigureAwait(false))
        {
            return Result<PropostaLida>.Failure(ChamadaErrors.NumeroJaUsado());
        }

        Result<PropostaDaChamada> proposta = await montagem
            .MontarAsync(pedido, fase, agora, cancellationToken)
            .ConfigureAwait(false);

        return proposta.IsFailure
            ? Result<PropostaLida>.ValidationFailure(proposta.Errors)
            : Result<PropostaLida>.Success(new PropostaLida(fase.Ofertas, fase.DadoDeElegibilidadeDoFada, proposta.Value!));
    }
}

/// <summary>A proposta e o que a versão do edital de onde ela saiu diz dos cursos e do FADA.</summary>
public sealed record PropostaLida(
    IReadOnlyList<OfertaNaVersaoVigente> Ofertas, string? DadoDeElegibilidadeDoFada, PropostaDaChamada Proposta);

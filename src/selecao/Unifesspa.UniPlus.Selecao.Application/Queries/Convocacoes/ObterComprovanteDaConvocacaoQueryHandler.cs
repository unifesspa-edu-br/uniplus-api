namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs.Comprovantes;

using Kernel.Results;

using Services.Comprovantes;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// Devolve o comprovante de um envio de formulário da convocação. O dono se confere primeiro, para que a convocação alheia
/// responda como inexistente; só então se lê e se decifra o comprovante pedido, e nenhum outro.
/// </summary>
public static class ObterComprovanteDaConvocacaoQueryHandler
{
    public static async Task<Result<ComprovanteDaConvocacaoDto>> Handle(
        ObterComprovanteDaConvocacaoQuery query,
        AcessoAConvocacao acesso,
        IComprovanteDaInscricaoRepository comprovantes,
        MontadorDoComprovanteDaConvocacao montador,
        IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(comprovantes);
        ArgumentNullException.ThrowIfNull(montador);

        Result<FormularioDeUmaConvocacao> pedido = await acesso
            .ObterFormularioAsync(query.ProcessoSeletivoId, query.Formulario, userContext, cancellationToken).ConfigureAwait(false);
        return pedido.IsFailure
            ? Result<ComprovanteDaConvocacaoDto>.Failure(pedido.Error!)
            : await LerAsync(pedido.Value!, query.Numero, comprovantes, montador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ComprovanteDaConvocacaoDto>> LerAsync(
        FormularioDeUmaConvocacao pedido, int numero, IComprovanteDaInscricaoRepository comprovantes,
        MontadorDoComprovanteDaConvocacao montador, CancellationToken cancellationToken)
    {
        ComprovanteNaPosicao? posicao = await comprovantes.ObterComprovanteDaConvocacaoAsync(
            pedido.Inscricao.Id, pedido.Convocacao.Convocacao.Id, pedido.Pedido.Formulario.Codigo.Valor, numero, cancellationToken)
            .ConfigureAwait(false);
        return posicao is null
            ? Result<ComprovanteDaConvocacaoDto>.Failure(ComprovanteDoNumero.NaoEncontrado)
            : Result<ComprovanteDaConvocacaoDto>.Success(
                await montador.MontarAsync(pedido, posicao, cancellationToken).ConfigureAwait(false));
    }
}

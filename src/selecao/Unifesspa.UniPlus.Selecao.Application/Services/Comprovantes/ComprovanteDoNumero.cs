namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O comprovante número <c>numero</c> de uma inscrição, lido e montado: o titular e a unidade que o emite pedem o comprovante do
/// mesmo modo, e só o pedido é lido e decifrado. O número que a inscrição não tem é recusado antes de qualquer montagem.
/// </summary>
internal static class ComprovanteDoNumero
{
    /// <summary>A recusa do número que não corresponde a nenhum comprovante emitido.</summary>
    public static DomainError NaoEncontrado { get; } = new(
        InscricaoErrorCodes.ComprovanteNaoEncontrado, "O comprovante solicitado não foi encontrado.");

    public static async Task<Result<ComprovanteDaInscricaoDto>> MontarAsync(
        Inscricao inscricao,
        int numero,
        IComprovanteDaInscricaoRepository comprovanteRepository,
        MontadorDoComprovante montador,
        VisaoDoComprovante visao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(comprovanteRepository);
        ArgumentNullException.ThrowIfNull(montador);

        ComprovanteNaPosicao? posicao = await comprovanteRepository
            .ObterComprovanteAsync(inscricao.Id, numero, cancellationToken).ConfigureAwait(false);

        return posicao is null
            ? Result<ComprovanteDaInscricaoDto>.Failure(NaoEncontrado)
            : await montador.MontarAsync(inscricao, posicao, visao, cancellationToken).ConfigureAwait(false);
    }
}

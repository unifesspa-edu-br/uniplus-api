namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class ManifestarInteresseCommandHandler
{
    /// <summary>
    /// A chamada vem do pedido, e não é escolhida aqui: com dois prazos abertos, um clique repetido confirmaria a outra
    /// chamada sem a pessoa pedir.
    /// </summary>
    public static async Task<Result<ComprovanteDaManifestacaoDto>> Handle(
        ManifestarInteresseCommand command,
        LeituraDaManifestacaoDoCandidato leitura,
        ConfirmacaoDeInteresse confirmacao,
        ApresentacaoDaManifestacaoDoCandidato apresentacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(confirmacao);
        ArgumentNullException.ThrowIfNull(apresentacao);

        Result<Inscricao> inscricao = await leitura.ObterEnviadaAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return inscricao.IsFailure
            ? Result<ComprovanteDaManifestacaoDto>.Failure(inscricao.Error!)
            : await ConfirmarAsync(inscricao.Value!, command.NumeroDaChamada, confirmacao, apresentacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ComprovanteDaManifestacaoDto>> ConfirmarAsync(Inscricao inscricao, int? numeroDaChamada,
        ConfirmacaoDeInteresse confirmacao, ApresentacaoDaManifestacaoDoCandidato apresentacao, CancellationToken cancellationToken)
    {
        Result<ManifestacaoDeInteresseRecebida> confirmada = await confirmacao
            .ConfirmarAsync(inscricao, numeroDaChamada, cancellationToken).ConfigureAwait(false);
        return confirmada.IsFailure
            ? Result<ComprovanteDaManifestacaoDto>.ValidationFailure(confirmada.Errors)
            : Result<ComprovanteDaManifestacaoDto>.Success(await apresentacao
                .ComprovanteAsync(inscricao, confirmada.Value!, cancellationToken).ConfigureAwait(false));
    }
}

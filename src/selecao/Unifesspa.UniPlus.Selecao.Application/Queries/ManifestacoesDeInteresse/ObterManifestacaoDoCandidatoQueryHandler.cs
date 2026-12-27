namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

/// <summary>
/// Lê as chamadas com prazo e o que o candidato confirmou em cada uma. A falta de prazo e o prazo encerrado são situações, e
/// não recusas: só a inscrição que não é do dono, ou não foi enviada, recusa a consulta.
/// </summary>
public sealed class ObterManifestacaoDoCandidatoQueryHandler(
    LeituraDaManifestacaoDoCandidato leitura, ApresentacaoDaManifestacaoDoCandidato apresentacao, TimeProvider relogio)
{
    public async Task<Result<ManifestacaoDeInteresseDoCandidatoDto>> Handle(
        ObterManifestacaoDoCandidatoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        DateTimeOffset agora = relogio.GetUtcNow();
        Result<ManifestacaoDoCandidato> lida = await leitura
            .LerAsync(query.ProcessoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        return lida.IsFailure
            ? Result<ManifestacaoDeInteresseDoCandidatoDto>.Failure(lida.Error!)
            : Result<ManifestacaoDeInteresseDoCandidatoDto>.Success(
                await apresentacao.SituacaoAsync(lida.Value!, agora, cancellationToken).ConfigureAwait(false));
    }
}

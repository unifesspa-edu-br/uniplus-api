namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Lê a inscrição enviada do dono do token, que a consulta e a confirmação conferem antes de tudo, e o que a consulta
/// mostra.
/// </summary>
public sealed class LeituraDaManifestacaoDoCandidato(
    InscricaoDoDono dono,
    IPrazosDaManifestacaoDeInteresseRepository prazos,
    IManifestacoesDeInteresseRepository confirmacoes,
    ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <summary>
    /// A inscrição enviada de quem chama. O rascunho responde como a inscrição que não existe: só quem enviou concorre às
    /// vagas remanescentes.
    /// </summary>
    internal async Task<Result<Inscricao>> ObterEnviadaAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<Inscricao> ativa = await dono
            .ObterAtivaAsync(processoSeletivoId, "confirmar o interesse nas vagas remanescentes", cancellationToken).ConfigureAwait(false);
        return ativa.IsFailure || ativa.Value!.Estado.Situacao == SituacaoInscricao.Enviada
            ? ativa
            : Result<Inscricao>.Failure(Inscricao.NaoEncontrada);
    }

    internal async Task<Result<ManifestacaoDoCandidato>> LerAsync(
        Guid processoSeletivoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await ObterEnviadaAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return inscricao.IsFailure
            ? Result<ManifestacaoDoCandidato>.Failure(inscricao.Error!)
            : await LerDaInscricaoAsync(inscricao.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O que a configuração publicada vigente prevê sobre a manifestação de interesse; valor nulo quando não a prevê.</summary>
    internal async Task<Result<ManifestacaoDeInteresse?>> LerDeclaracaoAsync(
        Guid processoSeletivoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(processoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<ManifestacaoDeInteresse?>.Failure(vigente.Error!)
            : Result<ManifestacaoDeInteresse?>.Success(vigente.Value!.Configuracao.ManifestacaoDeInteresse);
    }

    private async Task<Result<ManifestacaoDoCandidato>> LerDaInscricaoAsync(
        Inscricao inscricao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<PrazoDaManifestacaoDeInteresse> vigentes = await prazos
            .ListarVigentesAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (vigentes.Count > 0)
        {
            return Result<ManifestacaoDoCandidato>.Success(new(inscricao, vigentes,
                await confirmacoes.ListarDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false), null));
        }

        // Toda confirmação aponta um prazo: sem prazo no processo, não há confirmação a ler.
        Result<ManifestacaoDeInteresse?> declaracao = await LerDeclaracaoAsync(inscricao.ProcessoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        return declaracao.IsFailure
            ? Result<ManifestacaoDoCandidato>.Failure(declaracao.Error!)
            : Result<ManifestacaoDoCandidato>.Success(new(inscricao, [], [], declaracao.Value));
    }
}

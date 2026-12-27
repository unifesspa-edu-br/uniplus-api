namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Ingresso.Contracts;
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
    ConfiguracaoVigenteDoProcesso configuracoes,
    IConvocacaoReader convocacoes)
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

    /// <summary>
    /// Os prazos em que a convocação da inscrição impede a confirmação. Vale a declaração da versão guardada em cada prazo,
    /// lida só quando há convocação.
    /// </summary>
    internal async Task<Result<IReadOnlySet<Guid>>> PrazosImpedidosPelaConvocacaoAsync(
        Inscricao inscricao, IReadOnlyList<PrazoDaManifestacaoDeInteresse> doProcesso, CancellationToken cancellationToken)
    {
        if (!await ConvocadaAsync(inscricao, cancellationToken).ConfigureAwait(false))
        {
            return Result<IReadOnlySet<Guid>>.Success(new HashSet<Guid>());
        }

        Result<IReadOnlyDictionary<Guid, ManifestacaoDeInteresse>> declaracoes = await LerDeclaracoesDosPrazosAsync(
            doProcesso, cancellationToken).ConfigureAwait(false);
        return declaracoes.IsFailure
            ? Result<IReadOnlySet<Guid>>.Failure(declaracoes.Error!)
            : Result<IReadOnlySet<Guid>>.Success(ImpedidosAoConvocado(declaracoes.Value!));
    }

    private async Task<bool> ConvocadaAsync(Inscricao inscricao, CancellationToken cancellationToken) =>
        (await convocacoes.DaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false)).Count > 0;

    private static HashSet<Guid> ImpedidosAoConvocado(IReadOnlyDictionary<Guid, ManifestacaoDeInteresse> declaracoes) =>
        [.. declaracoes.Where(static declaracao => ChamadaDaManifestacao.ConvocadoNaoConfirma(declaracao.Value))
            .Select(static declaracao => declaracao.Key)];

    // Uma leitura por versão: os prazos das chamadas costumam guardar a mesma.
    private async Task<Result<IReadOnlyDictionary<Guid, ManifestacaoDeInteresse>>> LerDeclaracoesDosPrazosAsync(
        IReadOnlyList<PrazoDaManifestacaoDeInteresse> doProcesso, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ManifestacaoDeInteresse> porVersao = [];
        foreach (PrazoDaManifestacaoDeInteresse daVersao in doProcesso.DistinctBy(static prazo => prazo.VersaoConfiguracaoId))
        {
            Result<ManifestacaoDeInteresse> declaracao = await LerDeclaracaoDaVersaoAsync(daVersao, cancellationToken).ConfigureAwait(false);
            if (declaracao.IsFailure)
            {
                return Result<IReadOnlyDictionary<Guid, ManifestacaoDeInteresse>>.Failure(declaracao.Error!);
            }

            porVersao[daVersao.VersaoConfiguracaoId] = declaracao.Value;
        }

        return Result<IReadOnlyDictionary<Guid, ManifestacaoDeInteresse>>.Success(
            doProcesso.ToDictionary(static prazo => prazo.Id, prazo => porVersao[prazo.VersaoConfiguracaoId]));
    }

    private async Task<Result<ManifestacaoDeInteresse>> LerDeclaracaoDaVersaoAsync(
        PrazoDaManifestacaoDeInteresse prazo, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(prazo.ProcessoSeletivoId, prazo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure
            ? Result<ManifestacaoDeInteresse>.Failure(versao.Error!)
            : Result<ManifestacaoDeInteresse>.Success(versao.Value!.Configuracao.ManifestacaoDeInteresse
                ?? throw new InvalidOperationException("A versão guardada no prazo não prevê a manifestação de interesse."));
    }

    private async Task<Result<ManifestacaoDoCandidato>> LerDaInscricaoAsync(
        Inscricao inscricao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<PrazoDaManifestacaoDeInteresse> vigentes = await prazos
            .ListarVigentesAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (vigentes.Count > 0)
        {
            return await LerComPrazosAsync(inscricao, vigentes, cancellationToken).ConfigureAwait(false);
        }

        // Toda confirmação aponta um prazo: sem prazo no processo, não há confirmação a ler.
        Result<ManifestacaoDeInteresse?> declaracao = await LerDeclaracaoAsync(inscricao.ProcessoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        return declaracao.IsFailure
            ? Result<ManifestacaoDoCandidato>.Failure(declaracao.Error!)
            : Result<ManifestacaoDoCandidato>.Success(new(inscricao, [], [], new Dictionary<Guid, ManifestacaoDeInteresse>(), new HashSet<Guid>(), declaracao.Value));
    }

    private async Task<Result<ManifestacaoDoCandidato>> LerComPrazosAsync(
        Inscricao inscricao, IReadOnlyList<PrazoDaManifestacaoDeInteresse> vigentes, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, ManifestacaoDeInteresse>> declaracoes = await LerDeclaracoesDosPrazosAsync(
            vigentes, cancellationToken).ConfigureAwait(false);
        if (declaracoes.IsFailure)
        {
            return Result<ManifestacaoDoCandidato>.Failure(declaracoes.Error!);
        }

        HashSet<Guid> impedidos = await ConvocadaAsync(inscricao, cancellationToken).ConfigureAwait(false)
            ? ImpedidosAoConvocado(declaracoes.Value!)
            : [];
        return Result<ManifestacaoDoCandidato>.Success(new(inscricao, vigentes,
            await confirmacoes.ListarDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false),
            declaracoes.Value!, impedidos, null));
    }
}

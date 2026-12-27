namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Apura o efeito dos prazos anteriores sobre as inscrições candidatas.</summary>
public sealed class ConsultaDaManifestacaoParaChamada(
    IPrazosDaManifestacaoDeInteresseRepository prazos,
    IManifestacoesDeInteresseRepository confirmacoes,
    ConfiguracaoVigenteDoProcesso configuracoes) : IConsultaDaManifestacaoParaChamada
{
    public async Task<ResultadoDaManifestacaoParaChamada> ConsultarAsync(Guid processoSeletivoId, int numeroDaChamada,
        DateTimeOffset instante, IReadOnlyCollection<Guid> inscricoes, IReadOnlyCollection<Guid> convocadas,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDaChamada, 1);
        ArgumentNullException.ThrowIfNull(inscricoes);
        ArgumentNullException.ThrowIfNull(convocadas);
        if (numeroDaChamada == 1) return new(new HashSet<Guid>(), false);
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(vigente.Error!);
        ManifestacaoDeInteresse? declaracao = vigente.Value!.Configuracao.ManifestacaoDeInteresse;
        if (declaracao is null) return new(new HashSet<Guid>(), false);
        return await ConsultarComDeclaracaoAsync(processoSeletivoId, numeroDaChamada, instante, inscricoes, convocadas, declaracao.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ResultadoDaManifestacaoParaChamada> ConsultarComDeclaracaoAsync(Guid processoSeletivoId, int numeroDaChamada,
        DateTimeOffset instante, IReadOnlyCollection<Guid> inscricoes, IReadOnlyCollection<Guid> convocadas,
        ManifestacaoDeInteresse declaracao, CancellationToken cancellationToken)
    {
        List<PrazoDaManifestacaoDeInteresse> anteriores = (await prazos.ListarVigentesAsync(processoSeletivoId, cancellationToken)
            .ConfigureAwait(false)).Where(p => p.NumeroDaChamada.Valor < numeroDaChamada).ToList();
        bool aviso = declaracao == ManifestacaoDeInteresse.UmaVez ? anteriores.Count == 0
            : !anteriores.Any(p => p.NumeroDaChamada.Valor == numeroDaChamada - 1);
        return new(await ApurarAsync(processoSeletivoId, anteriores, inscricoes, convocadas, instante, cancellationToken).ConfigureAwait(false), aviso);
    }

    private async Task<HashSet<Guid>> ApurarAsync(Guid processoSeletivoId, IReadOnlyList<PrazoDaManifestacaoDeInteresse> anteriores,
        IReadOnlyCollection<Guid> inscricoes, IReadOnlyCollection<Guid> convocadas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (inscricoes.Count == 0 || !anteriores.Any(p => p.Fim < instante)) return [];
        Dictionary<Guid, ManifestacaoDeInteresse?> declaracoes = await LerDeclaracoesAsync(anteriores, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ManifestacaoDeInteresseRecebida> confirmadas = await confirmacoes
            .ListarDasInscricoesAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ManifestacaoDeInteresseRecebida> porInscricao = confirmadas.ToLookup(m => m.InscricaoId);
        HashSet<Guid> convocadasSet = convocadas.ToHashSet();
        return inscricoes.Distinct()
            .Where(inscricao => anteriores.Any(p => p.Fim < instante && Exclui(p, declaracoes[p.VersaoConfiguracaoId], porInscricao[inscricao], convocadasSet.Contains(inscricao))))
            .ToHashSet();
    }

    private async Task<Dictionary<Guid, ManifestacaoDeInteresse?>> LerDeclaracoesAsync(
        IReadOnlyList<PrazoDaManifestacaoDeInteresse> anteriores, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ManifestacaoDeInteresse?> declaracoes = [];
        foreach (PrazoDaManifestacaoDeInteresse prazo in anteriores.Where(p => p.Fim < instante).DistinctBy(p => p.VersaoConfiguracaoId))
        {
            Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(prazo.ProcessoSeletivoId,
                prazo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
            if (versao.IsFailure) throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(versao.Error!);
            declaracoes.Add(prazo.VersaoConfiguracaoId, versao.Value!.Configuracao.ManifestacaoDeInteresse);
        }
        return declaracoes;
    }

    private static bool Exclui(PrazoDaManifestacaoDeInteresse prazo, ManifestacaoDeInteresse? declaracao,
        IEnumerable<ManifestacaoDeInteresseRecebida> recebidas, bool convocada) => declaracao switch
        {
            ManifestacaoDeInteresse.UmaVez => !convocada && !recebidas.Any(m => m.ConfirmadaEm <= prazo.Fim),
            ManifestacaoDeInteresse.ConfirmaACadaChamada => !recebidas.Any(m => m.NumeroDaChamada == prazo.NumeroDaChamada && m.ConfirmadaEm <= prazo.Fim),
            _ => false,
        };
}

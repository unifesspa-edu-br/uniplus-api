namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

internal sealed class ComposicaoDaBancaRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes) : IComposicaoDaBancaRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public async Task<IReadOnlyDictionary<Guid, string>> ObterNumerosDasPortariasAsync(Guid processoId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await contexto.Set<PortariaDeDesignacao>().AsNoTracking().Where(p => p.ProcessoSeletivoId == processoId && ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Numero, cancellationToken).ConfigureAwait(false);

    public async Task<PortariaDeDesignacao?> ObterPortariaAsync(Guid processoId, string numeroNormalizado, CancellationToken cancellationToken) =>
        await contexto.Set<PortariaDeDesignacao>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProcessoSeletivoId == processoId && p.Numero == numeroNormalizado, cancellationToken).ConfigureAwait(false);

    // O banco recusa a segunda portaria de mesmo número no processo; ON CONFLICT evita o erro de unicidade, que abortaria a
    // transação em andamento, e a leitura seguinte devolve a portaria que venceu.
    public async Task<Guid> GarantirPortariaAsync(PortariaDeDesignacao candidata, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidata);
        await contexto.Database.ExecuteSqlRawAsync(
            $"INSERT INTO {SelecaoContribuicao.NomeDoEsquema}.portarias_de_designacao (id, processo_seletivo_id, numero, created_at) " +
            "VALUES ({0}, {1}, {2}, {3}) ON CONFLICT (processo_seletivo_id, numero) DO NOTHING",
            [candidata.Id, candidata.ProcessoSeletivoId, candidata.Numero, JanelaDeTempo.EmUtc(instante)!.Value],
            cancellationToken).ConfigureAwait(false);
        return await contexto.Set<PortariaDeDesignacao>().AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == candidata.ProcessoSeletivoId && p.Numero == candidata.Numero)
            .Select(p => p.Id).SingleAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Adicionar(DesignacaoNaBanca designacao) => contexto.Set<DesignacaoNaBanca>().Add(designacao);

    public void AdicionarSubstituicao(SubstituicaoNaBanca substituicao) => contexto.Set<SubstituicaoNaBanca>().Add(substituicao);

    public void Remover(DesignacaoNaBanca designacao) => contexto.Set<DesignacaoNaBanca>().Remove(designacao);

    public Task<ComposicaoDaBanca?> ObterParaAlterarComposicaoEmMontagemAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        ObterComBloqueioAsync(processoId, faseId, etapaId, bancaId, InstrucaoDeBloqueio.BancaCompartilhada, cancellationToken);

    public Task<ComposicaoDaBanca?> ObterParaAlterarDesignacoesESubstituicoesAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        ObterComBloqueioAsync(processoId, faseId, etapaId, bancaId, InstrucaoDeBloqueio.BancaExclusivaQueAceitaLinhasFilhas, cancellationToken);

    private async Task<ComposicaoDaBanca?> ObterComBloqueioAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, InstrucaoDeBloqueio instrucao, CancellationToken cancellationToken)
    {
        if (!await BancaNoLugarAsync(processoId, faseId, etapaId, bancaId, false, cancellationToken).ConfigureAwait(false))
            return null;
        await _bloqueio.AdquirirAsync(instrucao, bancaId, processoId, cancellationToken).ConfigureAwait(false);
        return await BuscarComposicaoAsync(processoId, faseId, etapaId, bancaId, cancellationToken).ConfigureAwait(false);
    }

    public Task TravarParaDecidirAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.BancaCompartilhada, bancaId, processoId, cancellationToken);

    public async Task TravarParaEncaminharAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        if (contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException("O encaminhamento às bancas exige transação aberta.");
        foreach (Guid banca in bancas.Distinct().Order())
            await _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.BancaExclusivaQueAceitaLinhasFilhas, banca, processoId, cancellationToken).ConfigureAwait(false);
    }

    public async Task TravarParaRetiradaAsync(IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        foreach (Guid banca in bancas.Order())
            await _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.BancaExclusiva, banca, cancellationToken).ConfigureAwait(false);
    }

    public Task<ComposicaoDaBanca?> ObterParaLeituraAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken) =>
        BuscarComposicaoAsync(processoId, faseId, etapaId, bancaId, cancellationToken);

    private async Task<ComposicaoDaBanca?> BuscarComposicaoAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        if (!await BancaNoLugarAsync(processoId, faseId, etapaId, bancaId, true, cancellationToken).ConfigureAwait(false)) { return null; }
        List<DesignacaoNaBanca> designacoes = await contexto.Set<DesignacaoNaBanca>().Where(d => d.BancaId == bancaId).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<SubstituicaoNaBanca> substituicoes = await contexto.Set<SubstituicaoNaBanca>().Where(s => s.BancaId == bancaId).OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new ComposicaoDaBanca(bancaId, designacoes, substituicoes);
    }
    private async Task<bool> BancaNoLugarAsync(Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId,
        bool verificarIdentidade, CancellationToken cancellationToken)
    {
        Result<VinculosDaBanca> vinculos = VinculosDaBanca.From(faseId, bancaId, etapaId);
        return vinculos.IsSuccess
            && (!verificarIdentidade || await contexto.Set<IdentidadeDaBanca>().AnyAsync(b => b.Id == bancaId && b.ProcessoSeletivoId == processoId, cancellationToken).ConfigureAwait(false))
            && await BancasNoLugar.Consultar(contexto, processoId, vinculos.Value!).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PortariaDeDesignacaoRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes)
    : IPortariaDeDesignacaoRepository
{
    // A trava vem num comando anterior ao da leitura: quem esperou por ela lê as pessoas e as análises já gravadas.
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    private DbSet<PortariaDeDesignacao> Portarias => contexto.Set<PortariaDeDesignacao>();

    public async Task<IReadOnlyList<PortariaDeDesignacao>> ListarAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        await ComPartes(Portarias.AsNoTracking().Where(p => p.ProcessoSeletivoId == processoSeletivoId))
            .OrderBy(p => p.Data).ThenBy(p => p.Numero)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarAnalisesAsync(
        Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken) =>
        await contexto.Set<AnaliseDaPortaria>().AsNoTracking()
            .Where(a => a.PortariaId == portariaId && a.ProcessoSeletivoId == processoSeletivoId)
            .Select(a => a.AnaliseId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PortariaCitada>> ListarCitadasAsync(
        Guid processoSeletivoId, IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)> citacoes,
        CancellationToken cancellationToken)
    {
        Guid[] pedidas = [.. citacoes.Select(c => c.PortariaId).Distinct()];
        var numeros = await Portarias.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoSeletivoId && pedidas.Contains(p.Id))
            .Select(p => new { p.Id, p.Numero })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<Guid, PessoaCitada> pessoas = await PessoasCitadasAsync(processoSeletivoId, citacoes, cancellationToken)
            .ConfigureAwait(false);
        return [.. numeros.Select(p => new PortariaCitada(p.Id, p.Numero, [.. pessoas[p.Id]]))];
    }

    private async Task<ILookup<Guid, PessoaCitada>> PessoasCitadasAsync(
        Guid processoSeletivoId, IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)> citacoes,
        CancellationToken cancellationToken)
    {
        List<(Guid PortariaId, PessoaCitada Pessoa)> lidas = [];
        // Uma consulta por portaria e emissor: filtros soltos cruzariam a conta citada numa portaria com as outras.
        foreach (IGrouping<(Guid PortariaId, string Emissor), (Guid PortariaId, PessoaDaBanca Pessoa)> grupo in
            citacoes.GroupBy(c => (c.PortariaId, c.Pessoa.Emissor)))
        {
            lidas.AddRange(await PessoasDaPortariaAsync(processoSeletivoId, grupo, cancellationToken).ConfigureAwait(false));
        }

        return lidas.ToLookup(x => x.PortariaId, x => x.Pessoa);
    }

    private async Task<IReadOnlyList<(Guid PortariaId, PessoaCitada Pessoa)>> PessoasDaPortariaAsync(
        Guid processoSeletivoId, IGrouping<(Guid PortariaId, string Emissor), (Guid PortariaId, PessoaDaBanca Pessoa)> grupo,
        CancellationToken cancellationToken)
    {
        (Guid portariaId, string emissor) = grupo.Key;
        string[] contas = [.. grupo.Select(c => c.Pessoa.ContaId).Distinct()];
        var lidas = await contexto.Set<PessoaDaPortaria>().AsNoTracking()
            .Where(x => x.ProcessoSeletivoId == processoSeletivoId && x.PortariaId == portariaId
                && x.Pessoa.Emissor == emissor && contas.Contains(x.Pessoa.ContaId))
            .Select(x => new { x.Id, x.Pessoa.ContaId })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(x => (portariaId, new PessoaCitada(x.Id, new PessoaDaBanca(emissor, x.ContaId))))];
    }

    public async Task<IReadOnlyList<PortariaDeDesignacao>> ListarSemPessoasAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        await Portarias.AsNoTracking().Where(p => p.ProcessoSeletivoId == processoSeletivoId)
            .Include(p => p.Analises)
            .OrderBy(p => p.Data).ThenBy(p => p.Numero)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, int>> ContarPessoasAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> analiseIds, CancellationToken cancellationToken)
    {
        Guid[] pedidas = [.. analiseIds];
        return await contexto.Set<PessoaDaPortaria>().AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoSeletivoId && p.RetiradaEm == null && pedidas.Contains(p.AnaliseId))
            .GroupBy(p => p.PortariaId)
            .Select(grupo => new { PortariaId = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(c => c.PortariaId, c => c.Total, cancellationToken).ConfigureAwait(false);
    }

    public Task<PortariaDeDesignacao?> ObterAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken) =>
        ComPartes(Portarias.AsNoTracking().Where(p => p.Id == portariaId && p.ProcessoSeletivoId == processoSeletivoId))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PortariaDeDesignacao?> ObterComPessoasDasAnalisesAsync(
        Guid processoSeletivoId, Guid portariaId, IReadOnlyCollection<Guid> analiseIds, CancellationToken cancellationToken)
    {
        Guid[] pedidas = [.. analiseIds];
        return Portarias.AsNoTracking().Where(p => p.Id == portariaId && p.ProcessoSeletivoId == processoSeletivoId)
            .Include(p => p.Analises)
            .Include(p => p.Pessoas.Where(x => pedidas.Contains(x.AnaliseId)))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PortariaDeDesignacao>> ListarDaPessoaAsync(
        Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        (string emissor, string conta) = (pessoa.Emissor, pessoa.ContaId);
        return await Portarias.AsNoTracking()
            .Where(p => p.ProcessoSeletivoId == processoSeletivoId
                && p.Pessoas.Any(x => x.Pessoa.Emissor == emissor && x.Pessoa.ContaId == conta))
            .Include(p => p.Analises)
            .Include(p => p.Pessoas.Where(x => x.Pessoa.Emissor == emissor && x.Pessoa.ContaId == conta))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<PortariaDeDesignacao?> ObterParaAlteracaoAsync(
        Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken)
    {
        await _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.PortariaExclusiva, portariaId, processoSeletivoId, cancellationToken)
            .ConfigureAwait(false);
        return await ComPartes(Portarias.Where(p => p.Id == portariaId && p.ProcessoSeletivoId == processoSeletivoId))
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task TravarNumeracaoAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.NumeracaoDasPortarias, processoSeletivoId, cancellationToken);

    public Task<bool> ExisteNumeroAsync(Guid processoSeletivoId, string numero, Guid? excetoPortariaId, CancellationToken cancellationToken) =>
        Portarias.AnyAsync(
            p => p.ProcessoSeletivoId == processoSeletivoId && p.Numero == numero && p.Id != excetoPortariaId, cancellationToken);

    public async Task<ILookup<Guid, UsoDaPortaria>> ListarUsosAsync(
        IReadOnlyCollection<Guid> portariaIds, CancellationToken cancellationToken)
    {
        var usos = await contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(d => d.PortariaId != null && portariaIds.Contains(d.PortariaId.Value))
            .Join(
                contexto.Set<IdentidadeDaBanca>(),
                d => d.BancaId,
                b => b.Id,
                (d, b) => new { PortariaId = d.PortariaId!.Value, BancaId = b.BancaDeOrigemId ?? b.Id, Registrada = d.DesignadaEm != null })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return usos.ToLookup(u => u.PortariaId, u => new UsoDaPortaria(u.BancaId, u.Registrada));
    }

    public Task<uint?> ObterVersaoAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken) =>
        Portarias.AsNoTracking()
            .Where(p => p.Id == portariaId && p.ProcessoSeletivoId == processoSeletivoId)
            .Select(p => (uint?)EF.Property<uint>(p, "Version"))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PortariaDeDesignacao?> ObterParaEscolhaAsync(
        Guid processoSeletivoId, Guid pessoaDaPortariaId, CancellationToken cancellationToken)
    {
        await _bloqueio.AdquirirAsync(
            InstrucaoDeBloqueio.PortariaDaPessoaCompartilhada, pessoaDaPortariaId, processoSeletivoId, cancellationToken)
            .ConfigureAwait(false);
        return await ComPartes(Portarias.AsNoTracking().Where(
                p => p.ProcessoSeletivoId == processoSeletivoId && p.Pessoas.Any(x => x.Id == pessoaDaPortariaId)))
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task TravarParaConfirmarAsync(Guid processoSeletivoId, IReadOnlyCollection<Guid> portarias, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(portarias);
        return _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.PortariasCompartilhadas, portarias, processoSeletivoId, cancellationToken);
    }

    // A relação com a portaria é obrigatória e não apaga em cascata: tirar da coleção não apaga a linha.
    public void Excluir(PessoaDaPortaria pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        contexto.Set<PessoaDaPortaria>().Remove(pessoa);
    }

    public void MarcarAlterada(PortariaDeDesignacao portaria)
    {
        ArgumentNullException.ThrowIfNull(portaria);
        contexto.Entry(portaria).Property(p => p.Numero).IsModified = true;
    }

    public async Task AdicionarAsync(PortariaDeDesignacao portaria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(portaria);
        await Portarias.AddAsync(portaria, cancellationToken).ConfigureAwait(false);
    }

    public uint ObterVersaoDaLinha(PortariaDeDesignacao portaria)
    {
        ArgumentNullException.ThrowIfNull(portaria);
        return contexto.Entry(portaria).Property<uint>("Version").CurrentValue;
    }

    private static IQueryable<PortariaDeDesignacao> ComPartes(IQueryable<PortariaDeDesignacao> portarias) =>
        portarias.Include(p => p.Analises).Include(p => p.Pessoas);
}

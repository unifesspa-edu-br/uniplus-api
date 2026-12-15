namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, numa única consulta, o que a pessoa faz nas outras bancas do processo: as designações de titular registradas e não
/// revogadas e as substituições em que ela entra, quando se sobrepõem ao período.
/// </summary>
internal sealed class AtuacoesDaPessoaNasBancas(UniPlusDbContext contexto) : IAtuacoesDaPessoaNasBancas
{
    public async Task<IReadOnlyList<AtuacaoDaPessoaEmBanca>> ObterEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(periodo);
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesRegistradas(processoId, bancaAtualId)
            .Where(d => d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId);
        List<AtuacaoLida> lidas = await ComoTitular(designacoes, periodo).Concat(ComoSubstituta(designacoes, periodo))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(a => new AtuacaoDaPessoaEmBanca(a.BancaId, a.Inicio, a.Fim))];
    }

    private static IQueryable<AtuacaoLida> ComoTitular(IQueryable<DesignacaoNaBanca> designacoes, PeriodoDaSubstituicao periodo)
    {
        DateTimeOffset inicio = periodo.Inicio;
        DateTimeOffset fim = periodo.Fim;
        return designacoes
            .Where(d => d.Titularidade == TitularidadeNaBanca.Titular && d.VigenteDe < fim && (d.VigenteAte == null || inicio < d.VigenteAte))
            .Select(d => new AtuacaoLida { BancaId = d.BancaId, Inicio = d.VigenteDe, Fim = d.VigenteAte });
    }

    private IQueryable<AtuacaoLida> ComoSubstituta(IQueryable<DesignacaoNaBanca> designacoes, PeriodoDaSubstituicao periodo)
    {
        DateTimeOffset inicio = periodo.Inicio;
        DateTimeOffset fim = periodo.Fim;
        return contexto.Set<SubstituicaoNaBanca>().AsNoTracking()
            .Where(s => s.IniciadaEm < s.EncerradaEm && s.IniciadaEm < fim && inicio < s.EncerradaEm && designacoes.Any(d => d.Id == s.DesignacaoSubstitutaId))
            .Select(s => new AtuacaoLida { BancaId = s.BancaId, Inicio = s.IniciadaEm, Fim = s.EncerradaEm });
    }

    public async Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterTitularesEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        if (pessoas.Count == 0) { return []; }
        string[] emissores = [.. pessoas.Select(p => p.Emissor).Distinct(StringComparer.Ordinal)];
        string[] contas = [.. pessoas.Select(p => p.ContaId).Distinct(StringComparer.Ordinal)];
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesRegistradas(processoId, bancaAtualId)
            .Where(d => emissores.Contains(d.Pessoa.Emissor) && contas.Contains(d.Pessoa.ContaId));
        List<TitularLido> lidos = await TitularesDe(designacoes).Concat(SubstitutasDe(designacoes)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidos.SelectMany(lido => pessoas.Where(p => p.Emissor == lido.Emissor && p.ContaId == lido.ContaId)
            .Take(1).Select(p => new AtuacaoDeTitularEmBanca(p, new(lido.BancaId, lido.Inicio, lido.Fim))))];
    }

    private static IQueryable<TitularLido> TitularesDe(IQueryable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(d => d.Titularidade == TitularidadeNaBanca.Titular)
            .Select(d => new TitularLido { Emissor = d.Pessoa.Emissor, ContaId = d.Pessoa.ContaId, BancaId = d.BancaId, Inicio = d.VigenteDe, Fim = d.VigenteAte });

    private IQueryable<TitularLido> SubstitutasDe(IQueryable<DesignacaoNaBanca> designacoes) =>
        from s in contexto.Set<SubstituicaoNaBanca>().AsNoTracking()
        join d in designacoes on s.DesignacaoSubstitutaId equals d.Id
        where s.IniciadaEm < s.EncerradaEm
        select new TitularLido { Emissor = d.Pessoa.Emissor, ContaId = d.Pessoa.ContaId, BancaId = s.BancaId, Inicio = s.IniciadaEm, Fim = s.EncerradaEm };

    private IQueryable<DesignacaoNaBanca> DesignacoesRegistradas(Guid processoId, Guid bancaAtualId) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(d => d.BancaId != bancaAtualId && d.DesignadaEm != null &&
            d.RevogadaEm == null && contexto.Set<IdentidadeDaBanca>().Any(i => i.Id == d.BancaId && i.ProcessoSeletivoId == processoId));

    private sealed class TitularLido
    {
        public string Emissor { get; init; } = null!;
        public string ContaId { get; init; } = null!;
        public Guid BancaId { get; init; }
        public DateTimeOffset Inicio { get; init; }
        public DateTimeOffset? Fim { get; init; }
    }

    private sealed class AtuacaoLida
    {
        public Guid BancaId { get; init; }
        public DateTimeOffset Inicio { get; init; }
        public DateTimeOffset? Fim { get; init; }
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, numa única consulta por pedido, quem atua numa banca e o que a pessoa faz nas outras do processo: as designações de titular
/// registradas e não revogadas e as substituições em que ela entra. A banca encerrada fica de fora: nela ninguém mais atua.
/// </summary>
internal sealed class AtuacoesDaPessoaNasBancas(UniPlusDbContext contexto) : IAtuacoesDaPessoaNasBancas
{
    public async Task<IReadOnlyList<AtuacaoDaPessoaEmBanca>> ObterEmOutrasBancasAsync(Guid processoId, Guid bancaAtualId,
        PessoaDaBanca pessoa, PeriodoDaSubstituicao periodo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(periodo);
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesRegistradas(processoId).Where(d => d.BancaId != bancaAtualId)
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
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesRegistradas(processoId).Where(d => d.BancaId != bancaAtualId)
            .Where(d => emissores.Contains(d.Pessoa.Emissor) && contas.Contains(d.Pessoa.ContaId));
        List<TitularLido> lidos = await QuemAtuaAsync(designacoes, cancellationToken).ConfigureAwait(false);
        return [.. lidos.SelectMany(lido => pessoas.Where(p => p.Emissor == lido.Emissor && p.ContaId == lido.ContaId)
            .Take(1).Select(p => new AtuacaoDeTitularEmBanca(p, new(lido.BancaId, lido.Inicio, lido.Fim))))];
    }

    public async Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> ObterNaBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        List<TitularLido> lidos = await QuemAtuaAsync(DesignacoesRegistradas(processoId).Where(d => d.BancaId == bancaId), cancellationToken).ConfigureAwait(false);
        return [.. lidos.Select(static lido => new AtuacaoDeTitularEmBanca(new(lido.Emissor, lido.ContaId), new(lido.BancaId, lido.Inicio, lido.Fim)))];
    }

    private Task<List<TitularLido>> QuemAtuaAsync(IQueryable<DesignacaoNaBanca> designacoes, CancellationToken cancellationToken) =>
        TitularesDe(designacoes).Concat(SubstitutasDe(designacoes)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DesignacaoAtualDaPessoa>> ListarDesignacoesAtuaisAsync(
        Guid processoId, IReadOnlyCollection<PessoaDaBanca> pessoas, IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        ArgumentNullException.ThrowIfNull(bancas);
        if (pessoas.Count == 0 || bancas.Count == 0) { return []; }

        IQueryable<DesignacaoNaBanca> designacoes = DasPessoas(processoId, pessoas).Where(d => bancas.Contains(d.BancaId));
        List<DesignacaoLida> lidas = await Ler(designacoes.Where(DesignacaoNaBanca.EmMontagem), emMontagem: true)
            .Concat(Ler(designacoes.Where(DesignacaoNaBanca.RegistradaVigenteOuFutura(instante)), emMontagem: false))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(static lida => new DesignacaoAtualDaPessoa(
                lida.Emissor, lida.ContaId, lida.BancaId, lida.PortariaId, lida.Titularidade, lida.Funcao, lida.EmMontagem))];
    }

    public Task<bool> ConstaEmDesignacaoDaPortariaAsync(Guid portariaId, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return contexto.Set<DesignacaoNaBanca>().AnyAsync(
            d => d.PortariaId == portariaId && d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId,
            cancellationToken);
    }

    private IQueryable<DesignacaoNaBanca> DasPessoas(Guid processoId, IReadOnlyCollection<PessoaDaBanca> pessoas)
    {
        ParameterExpression designacao = Expression.Parameter(typeof(DesignacaoNaBanca), "d");
        Expression pares = Expression.Constant(false);
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            Expression<Func<DesignacaoNaBanca, bool>> par = d => d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId;
            pares = Expression.OrElse(pares, new SubstituirParametro(par.Parameters[0], designacao).Visit(par.Body)!);
        }

        return contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(d => contexto.Set<IdentidadeDaBanca>().Any(i => i.Id == d.BancaId && i.ProcessoSeletivoId == processoId))
            .Where(Expression.Lambda<Func<DesignacaoNaBanca, bool>>(pares, designacao));
    }

    private sealed class SubstituirParametro(ParameterExpression original, ParameterExpression substituto) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == original ? substituto : node;
    }

    private static IQueryable<DesignacaoLida> Ler(IQueryable<DesignacaoNaBanca> designacoes, bool emMontagem) =>
        designacoes.Select(d => new DesignacaoLida
        {
            Emissor = d.Pessoa.Emissor,
            ContaId = d.Pessoa.ContaId,
            BancaId = d.BancaId,
            PortariaId = d.PortariaId,
            Titularidade = d.Titularidade,
            Funcao = d.FuncaoNaBanca,
            EmMontagem = emMontagem,
        });

    private static IQueryable<TitularLido> TitularesDe(IQueryable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(d => d.Titularidade == TitularidadeNaBanca.Titular)
            .Select(d => new TitularLido { Emissor = d.Pessoa.Emissor, ContaId = d.Pessoa.ContaId, BancaId = d.BancaId, Inicio = d.VigenteDe, Fim = d.VigenteAte });

    private IQueryable<TitularLido> SubstitutasDe(IQueryable<DesignacaoNaBanca> designacoes) =>
        from s in contexto.Set<SubstituicaoNaBanca>().AsNoTracking()
        join d in designacoes on s.DesignacaoSubstitutaId equals d.Id
        where s.IniciadaEm < s.EncerradaEm
        select new TitularLido { Emissor = d.Pessoa.Emissor, ContaId = d.Pessoa.ContaId, BancaId = s.BancaId, Inicio = s.IniciadaEm, Fim = s.EncerradaEm };

    private IQueryable<DesignacaoNaBanca> DesignacoesRegistradas(Guid processoId) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(d => d.DesignadaEm != null && d.RevogadaEm == null &&
            contexto.Set<IdentidadeDaBanca>().Any(i => i.Id == d.BancaId && i.ProcessoSeletivoId == processoId) &&
            !contexto.Set<CadastroDaBanca>().Any(c => c.Id == d.BancaId && c.EncerradaEm != null));

    private sealed class DesignacaoLida
    {
        public string Emissor { get; init; } = null!;
        public string ContaId { get; init; } = null!;
        public Guid BancaId { get; init; }
        public Guid? PortariaId { get; init; }
        public TitularidadeNaBanca Titularidade { get; init; }
        public FuncaoNaBanca Funcao { get; init; }
        public bool EmMontagem { get; init; }
    }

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

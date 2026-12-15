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
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesRegistradas(processoId, bancaAtualId, pessoa);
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
            .Where(s => s.IniciadaEm < fim && inicio < s.EncerradaEm && designacoes.Any(d => d.Id == s.DesignacaoSubstitutaId))
            .Select(s => new AtuacaoLida { BancaId = s.BancaId, Inicio = s.IniciadaEm, Fim = s.EncerradaEm });
    }

    private IQueryable<DesignacaoNaBanca> DesignacoesRegistradas(Guid processoId, Guid bancaAtualId, PessoaDaBanca pessoa) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(d => d.BancaId != bancaAtualId && d.DesignadaEm != null &&
            d.RevogadaEm == null && d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId &&
            contexto.Set<IdentidadeDaBanca>().Any(i => i.Id == d.BancaId && i.ProcessoSeletivoId == processoId));

    private sealed class AtuacaoLida
    {
        public Guid BancaId { get; init; }
        public DateTimeOffset Inicio { get; init; }
        public DateTimeOffset? Fim { get; init; }
    }
}

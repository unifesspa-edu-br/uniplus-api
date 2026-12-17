namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// Implementação de <see cref="IAssinanteReader"/> (ADR-0056, ADR-0193): leitura direta do cadastro vivo, sem cache e
/// sem rastreamento, porque a autoridade vale no instante da decisão. Devolve também as pessoas inativas; as removidas
/// ficam de fora pelo filtro de exclusão lógica. Não lê nem decifra CPF e contatos.
/// </summary>
internal sealed class AssinanteReader : IAssinanteReader
{
    private const short Ativa = (short)SituacaoDoCadastroDeAssinante.Ativa;

    private readonly UniPlusDbContext _dbContext;
    private readonly IEmissorDasContas _emissor;

    public AssinanteReader(UniPlusDbContext dbContext, IEmissorDasContas emissor)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(emissor);
        _dbContext = dbContext;
        _emissor = emissor;
    }

    public async Task<IReadOnlyList<AssinanteView>> ListarPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        if (codigos.Count == 0) return [];

        string emissor = await _emissor.ObterAsync(cancellationToken).ConfigureAwait(false);
        string[] codigosDistintos = [.. codigos.Distinct(StringComparer.Ordinal)];
        List<DadosDoAssinante> registros = await Consultar(codigosDistintos, emissor).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (registros.Select(r => r.Codigo).Distinct(StringComparer.Ordinal).Count() != registros.Count)
            throw new InvalidOperationException("Há mais de um cadastro para a mesma conta no emissor configurado.");

        return [.. registros.Select(r => r.ParaView())];
    }

    public async Task<IReadOnlyList<AssinanteView>> ListarAptosDasUnidadesAsync(
        IReadOnlyCollection<Guid> unidadeIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(unidadeIds);
        if (unidadeIds.Count == 0) return [];
        string emissor = await _emissor.ObterAsync(cancellationToken).ConfigureAwait(false);
        return await _dbContext.CadastroDeAssinantes.AsNoTracking()
            .Where(r => unidadeIds.Contains(r.UnidadeId) && r.Situacao == Ativa && r.ContaEmissor == emissor
                && r.ContaCodigo != null && r.RevisaoDoAceite == r.RevisaoConfirmada)
            .OrderBy(r => r.Nome).ThenBy(r => r.ContaCodigo)
            .Select(r => new AssinanteView(r.ContaCodigo!, r.Nome, r.UnidadeId, true, true))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<DadosDoAssinante> Consultar(string[] codigos, string emissor) =>
        _dbContext.CadastroDeAssinantes.AsNoTracking()
            .Where(r => r.ContaEmissor == emissor && r.ContaCodigo != null && codigos.Contains(r.ContaCodigo))
            .OrderBy(r => r.ContaCodigo)
            .Select(r => new DadosDoAssinante(
                r.ContaCodigo!, r.Nome, r.UnidadeId, r.Situacao,
                AceiteDoPapelDeAssinante.Reidratar(r.RevisaoDoAceite, r.RevisaoConfirmada,
                    r.PrimeiroAceiteEm, r.UltimoAceiteEm, r.ContaEmissor, r.ContaCodigo)));

    private sealed record DadosDoAssinante(string Codigo, string Nome, Guid UnidadeId, short Situacao, AceiteDoPapelDeAssinante Aceite)
    {
        public override string ToString() => nameof(DadosDoAssinante);

        public AssinanteView ParaView() => new(Codigo, Nome, UnidadeId, Situacao == Ativa, Situacao == Ativa && Aceite.Vigente);
    }
}

namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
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

    public AssinanteReader(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<AssinanteView>> ListarPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        if (codigos.Count == 0) return [];

        string[] codigosDoLote = [.. codigos.Distinct(StringComparer.Ordinal)];
        List<CadastroDeAssinanteRecord> registros = await _dbContext.CadastroDeAssinantes
            .AsNoTracking()
            .Where(r => r.ContaCodigo != null && codigosDoLote.Contains(r.ContaCodigo))
            .OrderBy(r => r.ContaCodigo)
            .ThenBy(r => r.ContaEmissor)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. registros.Select(ParaView)];
    }

    // A pessoa só chega ao leitor com conta vinculada, então o código nunca é nulo aqui.
    private static AssinanteView ParaView(CadastroDeAssinanteRecord r) =>
        new(
            r.ContaCodigo!,
            r.Nome,
            r.UnidadeId,
            r.Situacao == Ativa,
            r.Situacao == Ativa && AceiteDe(r).Vigente);

    private static AceiteDoPapelDeAssinante AceiteDe(CadastroDeAssinanteRecord r) =>
        AceiteDoPapelDeAssinante.Reidratar(r.RevisaoDoAceite, r.RevisaoConfirmada, r.PrimeiroAceiteEm, r.UltimoAceiteEm, r.ContaEmissor, r.ContaCodigo);
}

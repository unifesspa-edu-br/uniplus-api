namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// De onde vem um ato da banca: o tipo da fase em que a banca atua, a versão da configuração que regeu o ato e a identidade
/// permanente da banca. Os três valores são gravados juntos, e nenhum é vazio.
/// </summary>
public sealed record OrigemDoAtoDaBanca
{
    public OrigemDoAtoDaBanca(Guid tipoFaseOrigemId, Guid versaoConfiguracaoId, Guid bancaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(tipoFaseOrigemId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        TipoFaseOrigemId = tipoFaseOrigemId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        BancaId = bancaId;
    }

    /// <summary>O tipo da fase do cronograma em que a banca atua, o mesmo que identifica a fase em todas as versões.</summary>
    public Guid TipoFaseOrigemId { get; }

    /// <summary>A versão publicada da configuração em que o acesso ao ato foi decidido.</summary>
    public Guid VersaoConfiguracaoId { get; }

    /// <summary>A identidade permanente da banca que atuou.</summary>
    public Guid BancaId { get; }
}

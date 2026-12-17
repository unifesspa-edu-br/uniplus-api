namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O registro de que o arquivo de envio ao INEP foi gerado: quem, quando, para qual edição e com
/// qual leiaute. Nem o arquivo nem os CPFs são guardados.
/// </summary>
public sealed class GeracaoDeEnvioAoInep : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ProcessoSeletivoId { get; private init; }

    public Guid EtapaProcessoId { get; private init; }

    public string EdicaoCodigo { get; private init; } = null!;

    public string LeiauteCodigo { get; private init; } = null!;

    public string LeiauteVersao { get; private init; } = null!;

    public string LeiauteHash { get; private init; } = null!;

    public string GeradoPor { get; private init; } = null!;

    /// <summary>O nome de quem gerou, como o token o trazia na ação.</summary>
    public string? GeradoPorNome { get; private init; }

    public DateTimeOffset GeradoEm { get; private init; }

    public int TotalDeCpfs { get; private init; }

    // Construtor de materialização do EF Core.
    private GeracaoDeEnvioAoInep()
    {
    }

    public static GeracaoDeEnvioAoInep Registrar(
        EdicaoDoEnemDaEtapa edicao, string leiauteCodigo, string leiauteVersao, string leiauteHash,
        AutoriaDoRegistro autoria, int totalDeCpfs)
    {
        ArgumentNullException.ThrowIfNull(edicao);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteCodigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteVersao);
        ArgumentOutOfRangeException.ThrowIfNegative(totalDeCpfs);
        ConferirOLeiaute(leiauteCodigo, leiauteVersao, leiauteHash);
        return new GeracaoDeEnvioAoInep(edicao, leiauteCodigo, leiauteVersao, leiauteHash, autoria, totalDeCpfs);
    }

    private GeracaoDeEnvioAoInep(EdicaoDoEnemDaEtapa edicao, string leiauteCodigo, string leiauteVersao,
        string leiauteHash, AutoriaDoRegistro autoria, int totalDeCpfs)
    {
        ProcessoSeletivoId = edicao.ProcessoSeletivoId;
        EtapaProcessoId = edicao.EtapaProcessoId;
        EdicaoCodigo = edicao.EdicaoCodigo;
        LeiauteCodigo = leiauteCodigo;
        LeiauteVersao = leiauteVersao;
        LeiauteHash = leiauteHash;
        GeradoPor = autoria.RegistradoPor;
        GeradoPorNome = autoria.RegistradoPorNome;
        GeradoEm = autoria.RegistradoEm;
        TotalDeCpfs = totalDeCpfs;
    }

    private static void ConferirOLeiaute(string leiauteCodigo, string leiauteVersao, string leiauteHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteCodigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteVersao);
        if (!HashCanonicalComputer.IsValidHashShape(leiauteHash))
        {
            throw new ArgumentException("O hash do leiaute deve ser um SHA-256 em hexadecimal minúsculo.", nameof(leiauteHash));
        }
    }
}

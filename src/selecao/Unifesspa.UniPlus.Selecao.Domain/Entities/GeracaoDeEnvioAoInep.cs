namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O registro de que o arquivo de envio ao INEP foi gerado: quem, quando, para qual edição e com
/// qual leiaute. Nem o arquivo nem os CPFs são guardados.
/// </summary>
public sealed class GeracaoDeEnvioAoInep : IForensicEntity
{
    public const int LimiteDeInscricoesPorParte = 1000;

    private readonly List<InscricaoNaParteDoEnvio> _inscricoesNasPartes = [];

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

    public IReadOnlyList<InscricaoNaParteDoEnvio> InscricoesNasPartes =>
        [.. _inscricoesNasPartes.OrderBy(static inscricao => inscricao.NumeroDaParte).ThenBy(static inscricao => inscricao.InscricaoId)];

    public IReadOnlyList<ParteDoEnvio> Partes =>
        [.. _inscricoesNasPartes.GroupBy(static inscricao => inscricao.NumeroDaParte)
            .OrderBy(static grupo => grupo.Key)
            .Select(static grupo => new ParteDoEnvio(grupo.Key, grupo.Count()))];

    public int TotalDePartes => Partes.Count;

    public IReadOnlyList<Guid> InscricaoIdsDaParte(int numeroDaParte) =>
        [.. _inscricoesNasPartes.Where(inscricao => inscricao.NumeroDaParte == numeroDaParte)
            .Select(static inscricao => inscricao.InscricaoId).Order()];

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

    public void DividirEmPartes(IReadOnlyList<Guid> inscricaoIds)
    {
        if (_inscricoesNasPartes.Count > 0)
        {
            throw new InvalidOperationException("O envio já foi dividido em partes.");
        }

        ConferirOsIdsDaDivisao(inscricaoIds);
        RegistrarInscricoesNasPartes(inscricaoIds);
    }

    private void ConferirOsIdsDaDivisao(IReadOnlyList<Guid> inscricaoIds)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        if (inscricaoIds.Count == 0 || inscricaoIds.Count != TotalDeCpfs)
        {
            throw new ArgumentException("A quantidade de inscrições deve ser positiva e igual ao total de CPFs.", nameof(inscricaoIds));
        }

        for (int indice = 0; indice < inscricaoIds.Count; indice++)
        {
            if (inscricaoIds[indice] == Guid.Empty || (indice > 0 && inscricaoIds[indice - 1].CompareTo(inscricaoIds[indice]) >= 0))
            {
                throw new ArgumentException("Os identificadores devem ser preenchidos e estar em ordem crescente, sem repetição.", nameof(inscricaoIds));
            }
        }
    }

    private void RegistrarInscricoesNasPartes(IReadOnlyList<Guid> inscricaoIds)
    {
        for (int indice = 0; indice < inscricaoIds.Count; indice++)
        {
            int numeroDaParte = (indice / LimiteDeInscricoesPorParte) + 1;
            _inscricoesNasPartes.Add(InscricaoNaParteDoEnvio.Registrar(Id, inscricaoIds[indice], numeroDaParte));
        }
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

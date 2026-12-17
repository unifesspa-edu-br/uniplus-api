namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O registro de que o arquivo de envio ao INEP foi gerado: quem, quando, para qual edição, com
/// qual leiaute e em qual fase, versão da configuração e banca. Nem o arquivo nem os CPFs são guardados.
/// </summary>
public sealed class GeracaoDeEnvioAoInep : IForensicEntity
{
    public const int LimiteDeInscricoesPorParte = 1000;

    private readonly List<InscricaoNaParteDoEnvio> _inscricoesNasPartes = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ProcessoSeletivoId { get; private init; }

    public Guid EtapaProcessoId { get; private init; }

    public string EdicaoCodigo { get; private init; } = null!;

    /// <summary>
    /// A fase, a versão da configuração e a banca em que o envio foi autorizado. Só é nula nos envios gerados antes de a
    /// origem ser guardada, que não a tinham gravada e não a ganham depois.
    /// </summary>
    public OrigemDoAtoDaBanca? Origem { get; private init; }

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
        EdicaoDoEnemDaEtapa edicao, OrigemDoAtoDaBanca origem, string leiauteCodigo, string leiauteVersao, string leiauteHash,
        AutoriaDoRegistro autoria, IReadOnlyCollection<Guid> inscricaoIds)
    {
        ArgumentNullException.ThrowIfNull(edicao);
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteCodigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(leiauteVersao);
        ConferirOLeiaute(leiauteCodigo, leiauteVersao, leiauteHash);
        Guid[] idsOrdenados = OrdenarEConferirInscricoes(inscricaoIds);
        return new GeracaoDeEnvioAoInep(edicao, origem, leiauteCodigo, leiauteVersao, leiauteHash, autoria, idsOrdenados);
    }

    private GeracaoDeEnvioAoInep(EdicaoDoEnemDaEtapa edicao, OrigemDoAtoDaBanca origem, string leiauteCodigo, string leiauteVersao,
        string leiauteHash, AutoriaDoRegistro autoria, IReadOnlyCollection<Guid> inscricaoIds)
    {
        ProcessoSeletivoId = edicao.ProcessoSeletivoId;
        EtapaProcessoId = edicao.EtapaProcessoId;
        EdicaoCodigo = edicao.EdicaoCodigo;
        Origem = origem with { };
        LeiauteCodigo = leiauteCodigo;
        LeiauteVersao = leiauteVersao;
        LeiauteHash = leiauteHash;
        GeradoPor = autoria.RegistradoPor;
        GeradoPorNome = autoria.RegistradoPorNome;
        GeradoEm = autoria.RegistradoEm;
        TotalDeCpfs = inscricaoIds.Count;
        RegistrarInscricoesNasPartes(inscricaoIds);
    }

    private static Guid[] OrdenarEConferirInscricoes(IReadOnlyCollection<Guid> inscricaoIds)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        Guid[] ordenados = [.. inscricaoIds.Order()];
        if (ordenados.Length == 0 || ordenados[0] == Guid.Empty || ordenados.Distinct().Count() != ordenados.Length)
        {
            throw new ArgumentException("As inscrições devem ser preenchidas e não podem se repetir.", nameof(inscricaoIds));
        }
        return ordenados;
    }

    private void RegistrarInscricoesNasPartes(IReadOnlyCollection<Guid> inscricaoIds)
    {
        int indice = 0;
        foreach (Guid inscricaoId in inscricaoIds)
        {
            int numeroDaParte = (indice++ / LimiteDeInscricoesPorParte) + 1;
            _inscricoesNasPartes.Add(InscricaoNaParteDoEnvio.Registrar(Id, inscricaoId, numeroDaParte));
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

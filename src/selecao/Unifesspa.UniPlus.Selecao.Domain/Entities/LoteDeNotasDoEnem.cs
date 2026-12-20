namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma importação do retorno do INEP para um processo, uma etapa e uma edição do ENEM (ADR-0149).
/// Registra quem importou, quando, o hash do arquivo e o leiaute usado, e carrega os lançamentos,
/// as avaliações da etapa por oferta concorrida, os inscritos com linha e o que não virou nota. O arquivo em si não é guardado: traz nome e CPF de
/// todos os candidatos.
/// </summary>
/// <remarks>
/// Evidência append-only. A vigência é determinada por inscrição e reimportar nunca altera um lote anterior.
/// </remarks>
public sealed class LoteDeNotasDoEnem : IForensicEntity
{
    private readonly List<InscritoDoLoteDeNotas> _inscritos = [];
    private readonly List<LancamentoDeNota> _lancamentos = [];
    private readonly List<AvaliacaoDaEtapa> _avaliacoes = [];
    private readonly List<OcorrenciaDoLoteDeNotas> _ocorrencias = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>Guardado por valor, sem chave estrangeira: a etapa pertence à configuração do processo.</summary>
    public Guid EtapaProcessoId { get; private init; }

    public string EdicaoCodigo { get; private init; } = null!;

    public string LeiauteCodigo { get; private init; } = null!;

    public string LeiauteVersao { get; private init; } = null!;

    public string LeiauteHash { get; private init; } = null!;

    public string ArquivoHash { get; private init; } = null!;

    public string ImportadoPor { get; private init; } = null!;

    /// <summary>O nome de quem importou, como o token o trazia na ação.</summary>
    public string? ImportadoPorNome { get; private init; }

    public DateTimeOffset ImportadoEm { get; private init; }

    /// <summary>A versão divulgada do certame cujos pesos apuraram as avaliações do lote.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    public int TotalDeLinhas { get; private init; }

    public int TotalDeInscritosComNota { get; private init; }

    public int TotalDeLancamentos { get; private init; }

    public int TotalDeInscritosAtualizados => TotalDeInscritosComNota + TotalDeInscritosEmConflito;

    public int TotalDeLinhasSemInscrito { get; private init; }

    public int TotalDeInscritosEmConflito { get; private init; }

    public IReadOnlyCollection<InscritoDoLoteDeNotas> Inscritos => _inscritos;

    public IReadOnlyCollection<LancamentoDeNota> Lancamentos => _lancamentos;

    public IReadOnlyCollection<AvaliacaoDaEtapa> Avaliacoes => _avaliacoes;

    public IReadOnlyCollection<OcorrenciaDoLoteDeNotas> Ocorrencias => _ocorrencias;

    // Construtor de materialização do EF Core.
    private LoteDeNotasDoEnem()
    {
    }

    /// <summary>
    /// Cria o lote com os lançamentos, os inscritos e as ocorrências do cruzamento, e com as
    /// avaliações apuradas. Os totais saem do cruzamento, e não de quem chama, para não poderem
    /// divergir do conteúdo; cada avaliação precisa ser de uma inscrição do cruzamento e ter a
    /// situação que o cruzamento deu a ela.
    /// </summary>
    public static LoteDeNotasDoEnem Registrar(
        EdicaoDoEnemDaEtapa escopo, ArquivoDeRetornoImportado arquivo, AutoriaDoRegistro autoria,
        int totalDeLinhas, Guid versaoConfiguracaoId, ResultadoDoCruzamento cruzamento, ApuracaoDoLote apuracao)
    {
        ArgumentNullException.ThrowIfNull(escopo);
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(cruzamento);
        ArgumentNullException.ThrowIfNull(apuracao);
        cruzamento.ConferirLinhas(totalDeLinhas);
        cruzamento.ConferirAvaliacoes(apuracao.Avaliacoes);
        cruzamento.ConferirAvaliacoesDasLinhas(apuracao.LinhasEmConflito, apuracao.Avaliacoes);
        LoteDeNotasDoEnem lote = new(escopo, arquivo, autoria, totalDeLinhas, versaoConfiguracaoId, cruzamento);
        lote.RegistrarInscritosELancamentos(cruzamento.ComNota);
        lote.RegistrarAvaliacoesEOcorrencias(cruzamento, apuracao);
        return lote;
    }

    private LoteDeNotasDoEnem(EdicaoDoEnemDaEtapa escopo, ArquivoDeRetornoImportado arquivo,
        AutoriaDoRegistro autoria, int totalDeLinhas, Guid versaoConfiguracaoId, ResultadoDoCruzamento cruzamento)
        : this(escopo, arquivo, autoria)
    {
        VersaoConfiguracaoId = versaoConfiguracaoId;
        TotalDeLinhas = totalDeLinhas;
        TotalDeInscritosComNota = cruzamento.ComNota.Count;
        TotalDeLancamentos = cruzamento.ComNota.Sum(static i => i.Areas.Count);
        TotalDeLinhasSemInscrito = cruzamento.LinhasSemInscrito.Count;
        TotalDeInscritosEmConflito = cruzamento.Conflitos.Count;
    }

    private LoteDeNotasDoEnem(EdicaoDoEnemDaEtapa escopo, ArquivoDeRetornoImportado arquivo, AutoriaDoRegistro autoria)
    {
        ProcessoSeletivoId = escopo.ProcessoSeletivoId;
        EtapaProcessoId = escopo.EtapaProcessoId;
        EdicaoCodigo = escopo.EdicaoCodigo;
        LeiauteCodigo = arquivo.LeiauteCodigo;
        LeiauteVersao = arquivo.LeiauteVersao;
        LeiauteHash = arquivo.LeiauteHash;
        ArquivoHash = arquivo.ArquivoHash;
        ImportadoPor = autoria.RegistradoPor;
        ImportadoPorNome = autoria.RegistradoPorNome;
        ImportadoEm = autoria.RegistradoEm;
    }

    private void RegistrarInscritosELancamentos(IReadOnlyList<InscritoComNota> inscritos)
    {
        foreach (InscritoComNota inscrito in inscritos)
        {
            _inscritos.Add(InscritoDoLoteDeNotas.Registrar(Id, inscrito.InscricaoId, inscrito.NumeroDeInscricaoNoEnem));
            _lancamentos.AddRange(inscrito.Areas.Select(area => LancamentoDeNota.Registrar(
                Id, inscrito.InscricaoId, EtapaProcessoId, area.Area, area.Nota, area.Situacao)));
        }
    }

    private void RegistrarAvaliacoesEOcorrencias(ResultadoDoCruzamento cruzamento, ApuracaoDoLote apuracao)
    {
        _avaliacoes.AddRange(apuracao.Avaliacoes.Select(a => AvaliacaoDaEtapa.Registrar(Id, EtapaProcessoId, a)));
        _ocorrencias.AddRange(cruzamento.LinhasSemInscrito.Select(linha => OcorrenciaDoLoteDeNotas.LinhaSemInscrito(Id, linha.NumeroDaLinha, linha.CpfMascarado, linha.Nome, linha.Sexo)));
        _ocorrencias.AddRange(cruzamento.Conflitos.Select(c => OcorrenciaDoLoteDeNotas.ConflitoConferido(
            Id, c, [.. apuracao.LinhasEmConflito.Where(a => a.InscricaoId == c.InscricaoId)])));
    }
}

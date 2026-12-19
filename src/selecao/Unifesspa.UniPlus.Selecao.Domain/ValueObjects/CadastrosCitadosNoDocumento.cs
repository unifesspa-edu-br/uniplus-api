namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.Frozen;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Os cadastros citados são lidos uma vez, com um só instante de referência, em que vale a vigência do que se lê;
/// os cadastros vivos são consultados em sequência, sem visão isolada entre eles, e o congelamento os relê. A regra, o tipo de banca,
/// o tipo de etapa e a referência demográfica saem como cópia nova a cada busca, porque cada dono guarda a sua e o mapeamento
/// não aceita a mesma instância em dois donos.
/// </summary>
public sealed class CadastrosCitadosNoDocumento
{
    private readonly FrozenDictionary<string, UnidadeCitada> _unidades = FrozenDictionary<string, UnidadeCitada>.Empty;
    private readonly FrozenDictionary<string, TipoProcessoSnapshot> _tiposDeProcesso = FrozenDictionary<string, TipoProcessoSnapshot>.Empty;
    private readonly FrozenDictionary<string, OrigemDoTipoDeFase> _tiposDeFase = FrozenDictionary<string, OrigemDoTipoDeFase>.Empty;
    private readonly FrozenDictionary<string, TipoDeBancaCopiado> _tiposDeBanca = FrozenDictionary<string, TipoDeBancaCopiado>.Empty;
    private readonly FrozenDictionary<string, TipoEtapaSnapshot> _tiposDeEtapa = FrozenDictionary<string, TipoEtapaSnapshot>.Empty;
    private readonly FrozenDictionary<string, QuadroDePesosCitado> _quadrosDePesos = FrozenDictionary<string, QuadroDePesosCitado>.Empty;
    private readonly FrozenDictionary<string, CategoriaDeDocumentoCitada> _categoriasDeDocumento = FrozenDictionary<string, CategoriaDeDocumentoCitada>.Empty;
    private readonly FrozenDictionary<string, LocalidadeRegente> _localidades = FrozenDictionary<string, LocalidadeRegente>.Empty;
    private CadastrosDasVagasEDasExigenciasCitados _vagasEExigencias = new();
    private CadastrosDoCatalogoCitados _catalogo = new();

    /// <param name="lidoEm">O instante da leitura dos cadastros.</param>
    /// <param name="motivosDeDecisao">Os motivos de decisão do catálogo que o documento cita, inclusive os desativados; ausente é nenhum.</param>
    public CadastrosCitadosNoDocumento(
        DateTimeOffset lidoEm, IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado>? motivosDeDecisao = null)
    {
        LidoEm = lidoEm;
        MotivosDeDecisao = (motivosDeDecisao ?? new Dictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado>()).ToFrozenDictionary();
    }

    /// <summary>O instante da leitura dos cadastros, único para o documento inteiro: a vigência do que se lê vale nele.</summary>
    public DateTimeOffset LidoEm { get; }

    /// <summary>As unidades vivas, pelo código da unidade: a administradora do processo e as responsáveis pelas fases.</summary>
    public IReadOnlyDictionary<string, UnidadeCitada> Unidades
    {
        get => _unidades;
        init => _unidades = Congelado(value);
    }

    /// <summary>Os tipos de processo ativos, pelo código.</summary>
    public IReadOnlyDictionary<string, TipoProcessoSnapshot> TiposDeProcesso
    {
        get => _tiposDeProcesso;
        init => _tiposDeProcesso = Congelado(value);
    }

    /// <summary>Os tipos de fase vivos, pelo código, com o que a fase herda do cadastro.</summary>
    public IReadOnlyDictionary<string, OrigemDoTipoDeFase> TiposFase
    {
        get => _tiposDeFase;
        init => _tiposDeFase = Congelado(value);
    }

    /// <summary>Os tipos de banca vivos, pelo código, já como a cópia que a banca guarda.</summary>
    public IReadOnlyDictionary<string, TipoDeBancaCopiado> TiposDeBanca
    {
        get => _tiposDeBanca;
        init => _tiposDeBanca = Congelado(value);
    }

    /// <summary>Os tipos de etapa ativos, pelo código, já como a cópia que a etapa guarda.</summary>
    public IReadOnlyDictionary<string, TipoEtapaSnapshot> TiposDeEtapa
    {
        get => _tiposDeEtapa;
        init => _tiposDeEtapa = Congelado(value);
    }

    /// <summary>Os quadros de pesos por área do ENEM que o cadastro tem, pela resolução como o documento a cita.</summary>
    public IReadOnlyDictionary<string, QuadroDePesosCitado> QuadrosDePesos
    {
        get => _quadrosDePesos;
        init => _quadrosDePesos = Congelado(value);
    }

    /// <summary>As categorias de documento vivas, pelo código.</summary>
    public IReadOnlyDictionary<string, CategoriaDeDocumentoCitada> CategoriasDeDocumento
    {
        get => _categoriasDeDocumento;
        init => _categoriasDeDocumento = Congelado(value);
    }

    /// <summary>Os municípios que o Geo conhece, pelo código IBGE.</summary>
    public IReadOnlyDictionary<string, LocalidadeRegente> Localidades
    {
        get => _localidades;
        init => _localidades = Congelado(value);
    }

    /// <summary>
    /// A causa de a localidade citada não ter sido conferida, quando o Geo não respondeu; vazia quando ele respondeu, seja para
    /// confirmar o município, seja para dizer que não o conhece. Sem ela, a falta de conferência se confundiria com município inexistente.
    /// </summary>
    public DomainError? LocalidadeNaoConferida { get; init; }

    /// <summary>As regras, os dados do candidato, as versões de termo e os tipos de ato que o documento cita dos catálogos; vazio recusa todo código.</summary>
    public CadastrosDoCatalogoCitados Catalogo
    {
        get => _catalogo;
        init => _catalogo = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Os cadastros que a distribuição de vagas, o atendimento, o FADA e as exigências citam; vazio recusa todo código.</summary>
    public CadastrosDasVagasEDasExigenciasCitados VagasEExigencias
    {
        get => _vagasEExigencias;
        init => _vagasEExigencias = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Os motivos de decisão do catálogo, ativos e desativados, pelo código do tipo de decisão e pelo código do motivo, como o documento os cita.</summary>
    public IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> MotivosDeDecisao { get; }

    internal UnidadeCitada? Unidade(string? codigo) => Achado(_unidades, codigo);

    internal TipoProcessoSnapshot? TipoDeProcesso(string? codigo) => Achado(_tiposDeProcesso, codigo);

    internal OrigemDoTipoDeFase? TipoFase(string? codigo) => Achado(_tiposDeFase, codigo);

    internal TipoDeBancaCopiado? TipoDeBanca(string? codigo) => Achado(_tiposDeBanca, codigo)?.NovaCopia();

    internal TipoEtapaSnapshot? TipoDeEtapa(string? codigo) => Achado(_tiposDeEtapa, codigo)?.NovaCopia();

    internal QuadroDePesosCitado? QuadroDePesos(string? resolucao) => Achado(_quadrosDePesos, resolucao);

    internal CategoriaDeDocumentoCitada? Categoria(string? codigo) => Achado(_categoriasDeDocumento, codigo);

    internal LocalidadeRegente? Localidade(string? codigoIbge) => Achado(_localidades, codigoIbge);

    internal OfertaDeCursoCitada? OfertaDeCurso(string? codigo) => Achado(_vagasEExigencias.OfertasDeCurso, codigo);

    internal ModalidadeNoCadastro? Modalidade(string? codigo) => Achado(_vagasEExigencias.Modalidades, codigo);

    internal ModalidadeDaConvocacaoCopiada? ModalidadeDaConvocacao(string? codigo) =>
        Modalidade(codigo) is { } modalidade ? ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.Id) : null;

    internal ReferenciaReservaDemograficaSnapshot? ReferenciaDemografica(string? codigo) => Achado(_vagasEExigencias.ReferenciasDemograficas, codigo)?.NovaCopia();

    internal OpcaoDeAtendimentoCitada? CondicaoDeAtendimento(string? codigo) => Achado(_vagasEExigencias.CondicoesDeAtendimento, codigo);

    internal OpcaoDeAtendimentoCitada? RecursoDeAcessibilidade(string? codigo) => Achado(_vagasEExigencias.RecursosDeAcessibilidade, codigo);

    internal OpcaoDeAtendimentoCitada? TipoDeDeficiencia(string? codigo) => Achado(_vagasEExigencias.TiposDeDeficiencia, codigo);

    internal CopiaDoTipoDeDocumento? TipoDeDocumento(string? codigo) => Achado(_vagasEExigencias.TiposDeDocumento, codigo);

    internal BaseLegalCongelada? BaseLegalDoFada(string? codigo) => Achado(_vagasEExigencias.BasesLegaisDoFada, codigo);

    internal DadoDoCandidatoCitado? DadoDoCandidato(string? codigo) => Achado(_catalogo.DadosDoCandidato, codigo);

    internal VersaoTermoEscolhida? VersaoDeTermo(string? codigo, int? numero) =>
        codigo is not null && numero is { } versao && _catalogo.VersoesDeTermo.TryGetValue((codigo, versao), out VersaoTermoEscolhida? achada) ? achada : null;

    internal bool TipoDeAtoVigente(string codigo) => _catalogo.TiposDeAto.Contains(codigo);

    internal RegraDoCatalogoCitada? Regra(string? codigo, string? versao) =>
        codigo is not null && versao is not null && _catalogo.Regras.TryGetValue((codigo, versao), out RegraDoCatalogoCitada? regra) ? regra.NovaCopia() : null;

    private static T? Achado<T>(IReadOnlyDictionary<string, T> cadastro, string? codigo)
        where T : class =>
        codigo is not null && cadastro.TryGetValue(codigo, out T? achado) ? achado : null;

    private static FrozenDictionary<string, T> Congelado<T>(IReadOnlyDictionary<string, T>? cadastro) =>
        (cadastro ?? throw new ArgumentNullException(nameof(cadastro))).ToFrozenDictionary(StringComparer.Ordinal);
}

/// <summary>A unidade que o documento cita: o id dela no cadastro e a cópia que o processo guarda; a fase a guarda só como responsável.</summary>
public sealed record UnidadeCitada(Guid OrigemId, UnidadeAdministradoraSnapshot Cadastro)
{
    internal UnidadeResponsavelSnapshot ComoResponsavel() => new(OrigemId, Cadastro.Codigo, Cadastro.Sigla, Cadastro.Nome);
}

/// <summary>O motivo de decisão do catálogo que o documento cita: o id dele e o que o catálogo diz, de onde a configuração declarada copia o descritivo.</summary>
public sealed record MotivoDoCatalogoCitado(
    Guid OrigemId, TipoMotivoDeDecisao Tipo, string Codigo, string Descricao, string? Subclassificacao, SentidoDoMotivo Sentido, bool Ativo);

/// <summary>A categoria de documento que o documento cita nos candidatos atendidos por uma banca.</summary>
public sealed record CategoriaDeDocumentoCitada(Guid OrigemId, string Codigo, string Nome);

/// <summary>
/// A regra do catálogo que o documento cita: o tipo dela, a referência que o processo congela e a declaração lida com ela,
/// com que se confere a configuração sem nova consulta ao catálogo.
/// </summary>
public sealed record RegraDoCatalogoCitada(TipoRegra Tipo, ReferenciaRegra Referencia, JsonElement DeclaracaoDaRegra)
{
    public static RegraDoCatalogoCitada De(RegraCatalogo regra)
    {
        ArgumentNullException.ThrowIfNull(regra);
        return new(regra.Tipo, regra.Referencia(), regra.DeclaracaoDaRegra);
    }

    internal RegraDoCatalogoCitada NovaCopia() => this with { Referencia = Referencia.NovaCopia() };
}

/// <summary>
/// O quadro de pesos por área do ENEM da resolução que o documento cita: os grupos de área cadastrados e os rótulos dos grupos que
/// faltam para a resolução estar completa, ou as causas de o domínio recusar linhas dela. O quadro incompleto ou recusado não serve à classificação.
/// </summary>
public sealed record QuadroDePesosCitado(IReadOnlyList<GrupoPesoAreaEnemCongelado> Grupos, IReadOnlyList<string> GruposAusentes)
{
    /// <summary>As causas de o domínio recusar copiar a resolução, uma por linha recusada; vazia quando o quadro foi copiado.</summary>
    public IReadOnlyList<DomainError> Recusas { get; init; } = [];

    /// <summary>A resolução existe no cadastro, mas o domínio recusou linhas dela: o quadro não tem grupos e leva as causas.</summary>
    public static QuadroDePesosCitado Recusado(IReadOnlyList<DomainError> recusas) => new([], []) { Recusas = recusas };

    /// <summary>Se a resolução tem peso cadastrado para todos os grupos de área.</summary>
    public bool Completo => GruposAusentes.Count == 0;
}

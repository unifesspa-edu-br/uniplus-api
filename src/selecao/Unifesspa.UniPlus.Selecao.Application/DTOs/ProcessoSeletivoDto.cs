namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

using Domain.Enums;
using Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>
/// Projeção de leitura do agregado <c>ProcessoSeletivo</c> (UNI-REQ-0014/0015). Cresce à medida que novas dimensões de configuração
/// ganham commands nas fatias seguintes.
/// </summary>
public sealed record ProcessoSeletivoDto(
    Guid Id,
    string Nome,
    // Identificador legível: read-back administrativo. null = ainda não
    // declarado, o que bloqueia a publicação.
    string? IdentificadorLegivel,
    TipoProcessoSnapshotDto TipoProcesso,
    CodigoComRotulo<SituacaoDoProcessoSeletivo> Situacao,
    CodigoComRotulo<OrigemCandidatos> OrigemCandidatos,
    UnidadeAdministradoraSnapshotDto UnidadeAdministradora,
    // Localidade que rege a contagem dos prazos (UNI-REQ-0111): read-back administrativo,
    // sem o qual a tela de edição não consegue reler o que foi declarado na criação e
    // poderia reenviar valor divergente do salvo. Sempre presente — é NOT NULL desde a criação.
    LocalidadeRegenteDto Localidade,
    IReadOnlyList<EtapaProcessoDto> Etapas,
    AtendimentoEspecializadoDto? AtendimentoEspecializado,
    IReadOnlyList<ConfiguracaoDistribuicaoVagasDto> DistribuicaoVagas,
    ConfiguracaoDoFadaDto? Fada,
    bool? AplicaFada,
    // Quantos cursos o candidato escolhe na inscrição: read-back administrativo. null = ainda não
    // declarado, o que bloqueia a publicação.
    OpcoesDeCursoDto? OpcoesDeCurso,
    // Leitura para edição: null é por declarar e impede publicação. Municípios seguem a ordem
    // declarada; nome é copiado do Geo na última publicação ou retificação e fica null antes
    // da cópia e a cada nova declaração durante uma retificação.
    ProvaPresencialDto? ProvaPresencial,
    // Importação do resultado: null é por declarar, e o processo de resultado importado não publica sem ela.
    ImportacaoDoResultadoDto? ImportacaoDoResultado,
    // Cadastro de reserva por chamada: lista vazia é o processo sem reserva em nenhuma chamada, na ordem crescente do número da chamada, com a participação da reserva só na chamada que tem reserva.
    IReadOnlyList<CadastroDeReservaDaChamadaDto> CadastroDeReserva,
    // Como o edital prevê a manifestação de interesse: null é a manifestação não prevista, e o rótulo é só de leitura.
    CodigoComRotulo<ManifestacaoDeInteresse>? ManifestacaoDeInteresse,
    ConfiguracaoCascataRemanejamentoDto? Cascata,
    PreenchimentoDasVagasDto? PreenchimentoDasVagas,
    IReadOnlyList<CriterioDesempateDto> CriteriosDesempate,
    ConfiguracaoClassificacaoDto? Classificacao,
    IReadOnlyList<FaseCronogramaDto> CronogramaFases,
    IReadOnlyList<DocumentoExigidoDto> DocumentosExigidos,
    IReadOnlyList<RegraDeComprovacaoDto> RegrasDeComprovacao,
    ReferenciaTemporalDadosDto? ReferenciaTemporalDados,
    IReadOnlyList<ConfiguracaoDerivacaoDto> RegrasDerivacao,
    // Somente leitura, calculado da oferta de vagas; não é aceito na gravação.
    IReadOnlyList<ConfiguracaoDerivacaoDto> DerivacoesDaOferta,
    // Formulários do processo (UNI-REQ-0144): read-back administrativo do que foi salvo antes
    // da publicação — o GET público projeta só da versão vigente, e não serve para reler a tela de
    // edição. Cada formulário traz os itens e os termos dele.
    IReadOnlyList<FormularioDto> Formularios,
    // Opções que o processo declara para os dados cuja fonte de valores é ele, como as edições do
    // ENEM admitidas: read-back administrativo. Declarar e coletar são passos
    // independentes, e o dado coletado só mostra as opções depois que um formulário o coleta.
    IReadOnlyList<OpcoesDoDadoDto> OpcoesDosDados,
    // Divulgação pública (UNI-REQ-0050): read-back administrativo pelo mesmo motivo
    // do formulário acima — sem ele, a tela de edição não conseguiria reler a
    // configuração salva e poderia sobrescrevê-la com o default ao reenviar. A regra de
    // abreviação não entra aqui: não é configuração viva, só existe congelada no envelope.
    ConfiguracaoDivulgacaoDto? ConfiguracaoDivulgacao,
    // Taxa de inscrição e isenção: read-back administrativo. null distingue
    // "ainda não declarado" (bloqueia publicação) de uma declaração explícita — diferente de
    // ConfiguracaoDivulgacao, aqui null NÃO é um estado publicável.
    ConfiguracaoTaxaInscricaoDto? ConfiguracaoTaxaInscricao,
    // Convenção de contagem dos prazos (UNI-REQ-0112): read-back administrativo, pelo mesmo
    // motivo das dimensões acima — sem ele, a tela não distingue "ainda não declarei" de
    // "declarei e não sei qual", e reenviaria às cegas. null é estado publicável quando
    // nenhuma contagem do certame distingue dia útil.
    ReferenciaRegraDto? AlgoritmoContagemPrazo,
    DateTimeOffset CriadoEm)
{
    /// <summary>
    /// Hypermedia links (HATEOAS Level 1) — ver <see cref="EditalDto.Links"/>
    /// para a justificativa completa do padrão.
    /// </summary>
    [JsonPropertyName("_links")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Links { get; init; }
}

/// <summary>
/// DTO de leitura de <see cref="Domain.ValueObjects.ReferenciaTemporalDados"/>
/// Mesmo formato flat aceito por
/// <c>DefinirReferenciaTemporalDadosRequest</c> — round-trip GET→PUT direto.
/// <see langword="null"/> é o estado válido "nenhuma política configurada".
/// </summary>
public sealed record ReferenciaTemporalDadosDto(CodigoComRotulo<ReferenciaTipo> Tipo, DateOnly? Data, Guid? FaseId);

/// <summary>
/// DTO de leitura do número de opções de curso do processo (1 ou 2). Mesmo formato do corpo de
/// <c>PUT /opcoes-de-curso</c> — round-trip GET→PUT direto.
/// </summary>
public sealed record OpcoesDeCursoDto(int Numero, bool IndicaCursoDaListaDeEspera);

/// <summary>
/// DTO de leitura de <see cref="Domain.ValueObjects.UnidadeAdministradoraSnapshot"/>
/// (CA-04). Sempre presente — a Unidade administradora
/// é NOT NULL desde a criação do processo.
/// </summary>
public sealed record UnidadeAdministradoraSnapshotDto(
    Guid OrigemId, string Sigla, string Slug, string Nome, string Tipo,
    string? CidadeCodigoIbge, string? CidadeNome, string? CidadeUf);

/// <summary>
/// DTO de leitura da localidade que rege a contagem dos prazos (UNI-REQ-0111). Sempre
/// presente — declarada desde a criação. <c>Nome</c> e <c>Uf</c> são cache de exibição:
/// quem calcula prazo deriva município e UF do <c>CodigoIbge</c>, nunca destes.
/// </summary>
public sealed record LocalidadeRegenteDto(string CodigoIbge, string Nome, string Uf);

/// <summary>Identidade e rótulo do tipo congelados na criação do processo (UNI-REQ-0098).</summary>
public sealed record TipoProcessoSnapshotDto(Guid OrigemId, string Codigo, string Nome);

/// <summary>
/// Projeção de leitura da divulgação pública (UNI-REQ-0050). <see langword="null"/>
/// é o estado válido "sem configuração explícita" (default minimizado — só o número de
/// inscrição). Não carrega a regra de abreviação: ela não é configuração viva, e só existe
/// congelada no envelope de publicação.
/// </summary>
public sealed record ConfiguracaoDivulgacaoDto(IReadOnlyList<string> CamposPublicos, string? Justificativa);

/// <summary>
/// Projeção de leitura da taxa de inscrição e isenção. <see langword="null"/> é
/// "ainda não declarado" (bloqueia publicação, CA-01) — diferente de
/// <see cref="ConfiguracaoDivulgacaoDto"/>, aqui ausência não é estado publicável.
/// </summary>
public sealed record ConfiguracaoTaxaInscricaoDto(
    bool Cobra, decimal? Valor, IReadOnlyList<CodigoComRotulo<FundamentoIsencao>> Fundamentos);

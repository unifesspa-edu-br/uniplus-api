namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fada;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Agregado-raiz do certame (UNI-REQ-0014/0015): o administrador cria o processo em rascunho e monta
/// a configuração a partir dos cadastros de referência. Todas as entidades de configuração pendem
/// desta raiz e são acessadas e persistidas exclusivamente por ela.
/// </summary>
/// <remarks>
/// O documento normativo não pertence a esta raiz: é o ato publicado, em <c>Publicacoes</c> (ADR-0103/0105), que a
/// <see cref="VersaoConfiguracao"/> congelada (UNI-REQ-0019) referencia por valor, sem chave estrangeira (ADR-0061).
/// </remarks>
public sealed class ProcessoSeletivo : SoftDeletableEntity
{
    /// <summary>
    /// De quem é o processo: nome, identificador legível, tipo, origem dos candidatos e unidade administradora. O processo em memória pode
    /// tê-la incompleta até a conferência; o gravado a tem completa e se lê por <see cref="IdentidadeDoProcessoDeclarada.Conferida"/>.
    /// </summary>
    public IdentidadeDoProcessoDeclarada Identidade { get; private set; } = null!;

    public SituacaoDoProcessoSeletivo Situacao { get; private set; }

    /// <summary>A unidade dona, de quem é a gestão e a autorização do certame, resolvida uma única vez na criação (ADR-0056); sem FK entre schemas.</summary>
    public Guid UnidadeAdministradoraOrigemId { get; private set; }

    /// <summary>Município cujo calendário rege a contagem dos prazos (UNI-REQ-0111); não deriva da unidade administradora.</summary>
    public LocalidadeRegente? Localidade { get; private set; }

    /// <summary>Convenção de contagem dos prazos em dia útil (UNI-REQ-0112); uma por processo, para duas fases não lerem diferente o que é dia útil.</summary>
    public ReferenciaRegra? AlgoritmoContagemPrazo { get; private set; }

    private readonly List<FormularioProcesso> _formularios = [];

    /// <summary>Os formulários do processo (UNI-REQ-0144).</summary>
    public IReadOnlyList<FormularioProcesso> Formularios => [.. OrdemDaConfiguracao.Formularios(_formularios)];

    private readonly List<TermoExigidoFormulario> _termosExigidos = [];

    /// <summary>Os termos que os formulários exigem, congelados por versão (UNI-REQ-0086).</summary>
    public IReadOnlyList<TermoExigidoFormulario> TermosExigidos => [.. OrdemDaConfiguracao.TermosExigidos(_termosExigidos, _formularios)];

    private readonly List<EtapaProcesso> _etapas = [];
    public IReadOnlyList<EtapaProcesso> Etapas => [.. OrdemDaConfiguracao.Etapas(_etapas)];

    /// <summary>As etapas declaradas na fase <paramref name="faseCodigo"/>, na ordem em que foram enviadas.</summary>
    public IReadOnlyList<EtapaProcesso> EtapasDaFase(string faseCodigo) => [.. Etapas.Where(e => string.Equals(e.FaseCodigo, faseCodigo, StringComparison.Ordinal))];

    private readonly List<FaseCronograma> _cronogramaFases = [];

    /// <summary>O eixo temporal do certame, distinto das <see cref="Etapas"/> (eixo de pontuação).</summary>
    public IReadOnlyList<FaseCronograma> CronogramaFases => [.. OrdemDaConfiguracao.Fases(_cronogramaFases)];

    private readonly List<IdentidadeDaBanca> _identidadesDasBancas = [];

    /// <summary>As identidades das bancas das fases e etapas.</summary>
    public IReadOnlyCollection<IdentidadeDaBanca> IdentidadesDasBancas => _identidadesDasBancas.AsReadOnly();

    private readonly List<DocumentoExigido> _documentosExigidos = [];

    /// <summary>Documentos exigidos do certame, por fase, aplicabilidade e gatilho.</summary>
    public IReadOnlyCollection<DocumentoExigido> DocumentosExigidos => _documentosExigidos.AsReadOnly();

    /// <summary>Todo campo que o processo coleta: os itens dos formulários e os campos dos grupos repetíveis, que se distinguem pelo grupo.</summary>
    private readonly List<DadoColetado> _campos = [];

    /// <summary>Os itens dos formulários, com a ordem e a pré-condição de cada um; a pré-condição só cita dados anteriores.</summary>
    public IReadOnlyCollection<DadoColetado> DadosColetados => [.. Declaracao().Coleta.Itens];

    private readonly List<GrupoColetado> _gruposColetados = [];

    /// <summary>Os grupos repetíveis (UNI-REQ-0146), donos dos seus campos, que não entram em <see cref="DadosColetados"/>.</summary>
    public IReadOnlyList<GrupoColetado> GruposColetados => [.. OrdemDaConfiguracao.Grupos(_gruposColetados, _formularios)];

    /// <summary>Os itens e os campos dos grupos: todo campo que o processo apresenta ao candidato.</summary>
    public IReadOnlyList<DadoColetado> Campos => [.. OrdemDaConfiguracao.Campos(_campos, _formularios)];

    private readonly List<OpcaoDoDado> _opcoesDeclaradas = [];

    /// <summary>As opções que o processo declara para os dados de opções do processo; as do atendimento especializado vêm dele.</summary>
    public IReadOnlyList<OpcaoDoDado> OpcoesDeclaradas => [.. OrdemDaConfiguracao.OpcoesDeclaradas(_opcoesDeclaradas)];

    private readonly List<LimitesDeEscolhasDoDado> _limitesDeEscolhas = [];

    /// <summary>As quantidades de escolhas declaradas por dado, uma linha por dado, mesmo sem opções.</summary>
    public IReadOnlyList<LimitesDeEscolhasDoDado> LimitesDeEscolhas => _limitesDeEscolhas.AsReadOnly();

    /// <summary>A configuração de cada dado: as opções na ordem e os limites de escolhas.</summary>
    public IReadOnlyList<OpcoesDoDado> OpcoesDosDados => ConfiguracaoDasOpcoes.Agrupar(OpcoesDeclaradas, _limitesDeEscolhas);

    /// <summary>As opções do processo para o dado: as do atendimento especializado, quando ele gere o dado, ou as declaradas.</summary>
    public IReadOnlyList<OpcaoDoProcesso> OpcoesDoProcesso(string dadoCodigo) =>
        OpcoesDoProcessoPorDado.OpcoesDoProcesso(Declaracao(), dadoCodigo);

    /// <summary>
    /// Substitui por inteiro as opções e os limites de escolhas do dado: limite omitido fica ausente. Com qualquer recusa,
    /// nada muda; as recusas saem todas juntas.
    /// </summary>
    /// <param name="dadoNoCatalogo">O que o catálogo diz do dado; nulo quando o dado não está no catálogo.</param>
    /// <param name="leiautes">Os leiautes do INEP, que dizem quais edições do ENEM podem ser lidas.</param>
    public Result DefinirOpcoesDoDado(
        string dadoCodigo, IReadOnlyList<OpcaoNoDocumento> opcoes, int? quantidadeMinimaDeEscolhas, int? quantidadeMaximaDeEscolhas,
        DadoDoCatalogoParaOpcoes? dadoNoCatalogo, CatalogoDeLeiautesDoInep leiautes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dadoCodigo);
        ArgumentNullException.ThrowIfNull(opcoes);
        OpcoesLidas lidas = FormaDasOpcoes.Ler(dadoCodigo, opcoes);
        OpcoesDoDado proposta = new(dadoCodigo, lidas.Adotadas, quantidadeMinimaDeEscolhas, quantidadeMaximaDeEscolhas);
        return Editar(
            () => ConfiguracaoDasOpcoes.Planejar(Declaracao(), proposta, dadoNoCatalogo, leiautes, _opcoesDeclaradas, _limitesDeEscolhas, lidas.Recusadas),
            mudanca => AplicarMudanca(mudanca));
    }

    private readonly List<ConfiguracaoDerivacaoDado> _regrasDerivacao = [];

    /// <summary>As regras de derivação configuradas no processo; as da oferta de vagas entram em <see cref="DerivacoesEfetivas"/>.</summary>
    public IReadOnlyCollection<ConfiguracaoDerivacaoDado> RegrasDerivacao => _regrasDerivacao.AsReadOnly();

    /// <summary>As derivações configuradas e as que a oferta de vagas define.</summary>
    public IReadOnlyList<ConfiguracaoDerivacaoDado> DerivacoesEfetivas() =>
        Declaracao().DerivacoesEfetivas();

    private readonly List<RegraDeComprovacao> _regrasDeComprovacao = [];

    /// <summary>Todas as regras de comprovação configuradas para o processo.</summary>
    public IReadOnlyList<RegraDeComprovacao> RegrasDeComprovacao => [.. RegrasDeComprovacaoSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())];

    /// <summary>Regras de comprovação que não pertencem a um grupo.</summary>
    public IReadOnlyList<RegraDeComprovacao> RegrasDeComprovacaoSemGrupo => [.. OrdemDaConfiguracao.RegrasDeComprovacao(_regrasDeComprovacao.Where(static n => n.RegraQueContemId is null))];

    /// <summary>Âncora que resolve FAIXA_ETARIA; sem ela nenhum gatilho por idade pode existir.</summary>
    public ReferenciaTemporalDados? ReferenciaTemporalDados { get; private set; }

    public AtendimentoEspecializado? AtendimentoEspecializado { get; private set; }

    private readonly List<ConfiguracaoDistribuicaoVagas> _distribuicaoVagas = [];
    public IReadOnlyCollection<ConfiguracaoDistribuicaoVagas> DistribuicaoVagas => _distribuicaoVagas.AsReadOnly();

    /// <summary>Fator de Atenuação das Desigualdades de Acesso (FADA) (UNI-REQ-0015); só existe quando o processo declara que o aplica.</summary>
    public ConfiguracaoDoFada? Fada { get; private set; }

    public DeclaracaoDaProvaPresencial? ProvaPresencial { get; private set; }

    public DeclaracaoDaImportacaoDoResultado? ImportacaoDoResultado { get; private set; }

    private readonly List<CadastroDeReservaDaChamada> _cadastroDeReserva = [];

    /// <summary>O cadastro de reserva por chamada (UNI-REQ-0354, UNI-REQ-0355); sem declaração, o processo não tem reserva em nenhuma chamada.</summary>
    public CadastroDeReservaPorChamada CadastroDeReserva => CadastroDeReservaPorChamada.DeItensConferidos(_cadastroDeReserva);

    /// <summary>Como o edital prevê a manifestação de interesse depois da 1ª chamada (UNI-REQ-0503); nulo é a manifestação não prevista, que não impede a publicação.</summary>
    public ManifestacaoDeInteresse? ManifestacaoDeInteresse { get; private set; }

    /// <summary>Nulo é "ainda não declarado" e bloqueia a publicação; verdadeiro exige <see cref="Fada"/>.</summary>
    public bool? AplicaFada { get; private set; }

    /// <summary>Quantos cursos o candidato escolhe na inscrição; nulo bloqueia a publicação e o número não passa do de ofertas.</summary>
    public OpcoesDeCursoDoProcesso OpcoesDeCurso { get; private set; } = new(null, false);

    /// <summary>O maior número de opções de curso que a inscrição admite.</summary>
    public const int MaximoDeOpcoesDeCurso = 2;

    /// <summary>Cascata de remanejamento das cotas (UNI-REQ-0056); uma por processo, ausente significa nenhuma.</summary>
    public ConfiguracaoCascataRemanejamento? Cascata { get; private set; }

    public PreenchimentoDasVagas? Preenchimento { get; private set; }

    private readonly List<CriterioDesempate> _criteriosDesempate = [];
    public IReadOnlyList<CriterioDesempate> CriteriosDesempate => [.. OrdemDaConfiguracao.CriteriosDeDesempate(_criteriosDesempate)];

    /// <summary>Classificação: compõe por referência a fórmula, a precisão, a eliminação e a ordem de alocação.</summary>
    public ConfiguracaoClassificacao? Classificacao { get; private set; }

    /// <summary>Divulgação pública (UNI-REQ-0050); ausente é o padrão minimizado.</summary>
    public ConfiguracaoDivulgacao? ConfiguracaoDivulgacao { get; private set; }

    /// <summary>Taxa e isenção; nulo é "ainda não declarado" e bloqueia a publicação, ao contrário da divulgação.</summary>
    public ConfiguracaoTaxaInscricao? ConfiguracaoTaxaInscricao { get; private set; }

    private ProcessoSeletivo() { }

    /// <summary>
    /// A configuração como está agora, com cópias das coleções: uma mutação posterior da raiz não altera a declaração tirada.
    /// </summary>
    public ConfiguracaoDeclarada Declaracao() => Declaracao([]);

    public ConfiguracaoDeclarada Declaracao(IReadOnlyList<MotivoDeDecisaoDeclarado> motivos) => new(
        Identidade,
        CronogramaDeclarado.DasIdentidades(Localidade, AlgoritmoContagemPrazo, CronogramaFases, _identidadesDasBancas),
        AvaliacaoDeclarada.DasIdentidades(Etapas, CriteriosDesempate, Classificacao, _identidadesDasBancas),
        new VagasDeclaradas([.. _distribuicaoVagas], OpcoesDeCurso, AplicaFada, Fada, Cascata, AtendimentoEspecializado, Preenchimento),
        new ExigenciasDeclaradas([.. _documentosExigidos], RegrasDeComprovacao),
        ColetaDeclarada.ComOpcoesDosDados(OpcoesDosDados, Campos, GruposColetados, Formularios, TermosExigidos, [.. _regrasDerivacao], ReferenciaTemporalDados),
        new DivulgacaoETaxaDeclaradas(ConfiguracaoDivulgacao, ConfiguracaoTaxaInscricao))
    {
        ProvaPresencial = ProvaPresencial,
        ImportacaoDoResultado = ImportacaoDoResultado,
        CadastroDeReserva = CadastroDeReserva,
        ManifestacaoDeInteresse = ManifestacaoDeInteresse,
        MotivosDeDecisao = [.. motivos],
    };

    public static ProcessoSeletivo Criar(
        string nome,
        TipoProcessoSnapshot tipoProcesso,
        OrigemCandidatos origemCandidatos,
        Guid unidadeAdministradoraOrigemId,
        UnidadeAdministradoraSnapshot unidadeAdministradora,
        LocalidadeRegente localidade,
        IdentificadorLegivel identificadorLegivel)
    {
        RegrasDaCriacao.Conferir(nome, tipoProcesso, origemCandidatos, unidadeAdministradoraOrigemId, unidadeAdministradora, localidade, identificadorLegivel);

        return new ProcessoSeletivo
        {
            Identidade = new IdentidadeDoProcessoDeclarada(nome.Trim(), origemCandidatos, identificadorLegivel, tipoProcesso, unidadeAdministradora),
            UnidadeAdministradoraOrigemId = unidadeAdministradoraOrigemId,
            Localidade = localidade,
            Situacao = SituacaoDoProcessoSeletivo.Rascunho,
        };
    }

    /// <summary>
    /// O processo nasce em rascunho com o id e a configuração lida do documento. A adoção das declarações não passa por
    /// <c>Editar</c>; a conferência cabe à operação que recebe o processo.
    /// </summary>
    public static ProcessoSeletivo NascerDoDocumentoDoRascunho(Guid id, Guid unidadeAdministradoraOrigemId, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ProcessoSeletivo processo = new()
        {
            Id = id,
            Identidade = configuracao.Identidade,
            UnidadeAdministradoraOrigemId = unidadeAdministradoraOrigemId,
            Situacao = SituacaoDoProcessoSeletivo.Rascunho,
        };
        processo.AdotarDeclaracoesUnicas(configuracao);
        processo.AplicarMudanca(MudancaDaConfiguracao.Adotando(configuracao), configuracao.Cronograma.ConferenciasDasBancas.Com(configuracao.Avaliacao.ConferenciasDasBancas));

        return processo;
    }

    private void AdotarDeclaracoesUnicas(ConfiguracaoDeclarada declarada)
    {
        (Localidade, AlgoritmoContagemPrazo) = (declarada.Cronograma.Localidade, declarada.Cronograma.AlgoritmoContagemPrazo);
        (OpcoesDeCurso, AplicaFada, Fada) = (declarada.Vagas.OpcoesDeCurso, declarada.Vagas.AplicaFada, Vincular(declarada.Vagas.Fada));
        (Cascata, AtendimentoEspecializado, Preenchimento) = (Vincular(declarada.Vagas.Cascata), Vincular(declarada.Vagas.AtendimentoEspecializado), Vincular(declarada.Vagas.Preenchimento));
        (ConfiguracaoDivulgacao, ConfiguracaoTaxaInscricao) = (Vincular(declarada.DivulgacaoETaxa.ConfiguracaoDivulgacao), Vincular(declarada.DivulgacaoETaxa.ConfiguracaoTaxaInscricao));
        (Classificacao, ReferenciaTemporalDados) = (Vincular(declarada.Avaliacao.Classificacao), declarada.Coleta.ReferenciaTemporalDados);
        (ProvaPresencial, ImportacaoDoResultado, ManifestacaoDeInteresse) = (declarada.ProvaPresencial, declarada.ImportacaoDoResultado, declarada.ManifestacaoDeInteresse);
        SubstituirCadastroDeReserva(declarada.CadastroDeReserva);
    }

    /// <summary>Refaz as cópias dos cadastros ao congelar.</summary>
    public Result RecopiarAoCongelar(CopiasDoCongelamento copias)
    {
        ArgumentNullException.ThrowIfNull(copias);
        Result<PlanoDosItensDoCongelamento> plano = PlanoDosItensDoCongelamento.Planejar(Declaracao(), copias);
        if (plano.IsFailure) return Result.ValidationFailure(plano.Errors);
        plano.Value!.Aplicar(mudanca => AplicarMudanca(mudanca));
        CopiasVivasDoCronograma.Aplicar(CronogramaFases, Etapas, IdentidadesDasBancas, copias);
        ProtecaoDasExigencias.Planejar(Declaracao(), copias.ProtecaoVigente).Aplicar();
        ProvaPresencial = ProvaPresencial?.ComNomesDoGeo(copias.MunicipiosDoGeo);
        return Result.Success();
    }
    /// <summary>Substitui as etapas pontuadas. O caráter e o peso definem o divisor da média; a <c>Ordem</c> é só apresentação.</summary>
    public Result DefinirEtapas(IReadOnlyList<EtapaProcesso> etapas, ConferenciasDasBancasPorChave conferencias)
    {
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(conferencias);

        return Editar(
            () => RegrasDasEtapas.ConferirSubstituicao(Declaracao().ComConferenciasDasBancas(null, conferencias), etapas).Com(etapas),
            novas => AplicarMudanca(new MudancaDaConfiguracao { Etapas = Troca.Substituindo(_etapas, novas) },
                conferencias, LugarDaBanca.Etapa));
    }

    /// <summary>Define o atendimento especializado, sem deixar de fora um código que uma condição viva ainda cita.</summary>
    public Result DefinirAtendimentoEspecializado(AtendimentoEspecializado atendimento)
    {
        ArgumentNullException.ThrowIfNull(atendimento);

        return Editar(
            () => RegrasDoAtendimentoEspecializado.Recusa(Declaracao(), atendimento).Com(atendimento),
            nova => AtendimentoEspecializado = Vincular(nova));
    }

    /// <summary>Substitui a distribuição de vagas: uma configuração por oferta de curso, sem repetir a oferta.</summary>
    public Result DefinirDistribuicaoVagas(
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicaoVagas,
        DadosDeModalidade dadosDeModalidade)
    {
        ArgumentNullException.ThrowIfNull(distribuicaoVagas);
        ArgumentNullException.ThrowIfNull(dadosDeModalidade);

        return Editar(
            () => RegrasDaDistribuicaoDeVagas.ConferirSubstituicao(Declaracao(), distribuicaoVagas, dadosDeModalidade).Com(distribuicaoVagas),
            novas => Substituir(_distribuicaoVagas, novas));
    }

    /// <summary>Declara quantos cursos o candidato escolhe (1 ou 2), sem superar o de ofertas já gravadas.</summary>
    public Result DefinirOpcoesDeCurso(OpcoesDeCursoDoProcesso opcoes) =>
        Editar(
            () => RegrasDaDistribuicaoDeVagas.ConferirOpcoesDeCurso(Declaracao(), opcoes.Numero).Com(opcoes),
            declarado => OpcoesDeCurso = declarado);

    /// <summary>Declara se o processo aplica o Fator de Atenuação das Desigualdades de Acesso (FADA) (UNI-REQ-0015); a declaração e a configuração não podem divergir.</summary>
    public Result DefinirFada(bool aplica, ConfiguracaoDoFada? configuracao) =>
        Editar(
            () => RegrasDoFada.Conferir(Declaracao(), aplica, configuracao).Com((aplica, configuracao)),
            declaracao => (Fada, AplicaFada) = (Vincular(declaracao.configuracao), declaracao.aplica));

    public Result DefinirProvaPresencial(bool? temProvaPresencial, IReadOnlyList<MunicipioDeProvaInformado>? municipios, int limiteDeMunicipios) =>
        Editar(() => DeclaracaoDaProvaPresencial.Declarar(temProvaPresencial, municipios, limiteDeMunicipios),
            declaracao => ProvaPresencial = declaracao);

    /// <summary>Declara os relatórios que o processo de resultado importado importa e a primeira fase depois da importação; sem relatório e sem fase, volta a por declarar.</summary>
    public Result DefinirImportacaoDoResultado(IReadOnlyList<RelatorioInformado>? relatorios, Guid? primeiraFaseDepoisDaImportacaoId) =>
        Editar(() => RegrasDaImportacaoDoResultado.Planejar(Declaracao(), relatorios, primeiraFaseDepoisDaImportacaoId),
            declaracao => ImportacaoDoResultado = declaracao);

    /// <summary>Substitui o cadastro de reserva por chamada inteiro; a lista vazia deixa o processo sem reserva em nenhuma chamada.</summary>
    public Result DefinirCadastroDeReserva(IReadOnlyList<CadastroDeReservaInformado?>? chamadas) =>
        Editar(() => CadastroDeReservaPorChamada.Declarar(chamadas), SubstituirCadastroDeReserva);

    /// <summary>Declara como o edital prevê a manifestação de interesse pelo código de contrato; sem código, a manifestação não é prevista.</summary>
    public Result DefinirManifestacaoDeInteresse(string? codigo) =>
        Editar(() => DeclaracaoDaManifestacaoDeInteresse.Declarar(codigo), declarada => ManifestacaoDeInteresse = declarada);

    /// <summary>Define ou remove a divulgação pública (UNI-REQ-0050); nula volta ao padrão minimizado, que é publicável.</summary>
    public Result DefinirConfiguracaoDivulgacao(ConfiguracaoDivulgacao? configuracao) =>
        Editar(() => PlanejamentoDaEdicao.Livre(configuracao), nova => ConfiguracaoDivulgacao = Vincular(nova));

    /// <summary>Define ou remove a taxa e os fundamentos de isenção; nula volta a "não declarado", que bloqueia a publicação.</summary>
    public Result DefinirTaxaInscricao(ConfiguracaoTaxaInscricao? configuracao) =>
        Editar(() => PlanejamentoDaEdicao.Livre(configuracao), nova => ConfiguracaoTaxaInscricao = Vincular(nova));

    /// <summary>Define ou troca, em rascunho, a ordem de ocupação e o quadro de remanejamento das vagas.</summary>
    public Result DefinirPreenchimentoDasVagas(PreenchimentoDeclarado declarado) =>
        Editar(() => RegrasDoPreenchimentoDasVagas.Planejar(DistribuicaoVagas, declarado), novo => Preenchimento = Vincular(novo));

    /// <summary>Define ou remove a ordem antiga de remanejamento, usada por versões anteriores e pela retificação.</summary>
    public Result DefinirCascataRemanejamento(ConfiguracaoCascataRemanejamento? cascata) =>
        Editar(() => PlanejamentoDaEdicao.Livre(cascata), nova => Cascata = Vincular(nova));

    /// <summary>Substitui os critérios de desempate; todo <c>etapa_ref</c> precisa existir entre as etapas.</summary>
    public Result DefinirCriteriosDesempate(IReadOnlyList<CriterioDesempate> criterios)
    {
        ArgumentNullException.ThrowIfNull(criterios);

        return Editar(
            () => RegrasDoDesempate.ConferirSubstituicao(Declaracao(), criterios).Com(criterios),
            novos => Substituir(_criteriosDesempate, novos));
    }

    /// <summary>Define a classificação, conferindo o que depende de outras dimensões (etapa de cada eliminação, quadro de pesos do desempate).</summary>
    public Result DefinirClassificacao(ConfiguracaoClassificacao classificacao, IReadOnlyCollection<string>? agregadosDoEnem = null)
    {
        ArgumentNullException.ThrowIfNull(classificacao);

        return Editar(
            () => RegrasDaClassificacao.Planejar(Declaracao(), classificacao, LimitesDeEscolhas, agregadosDoEnem),
            plano =>
            {
                AplicarMudanca(plano.Mudanca);
                Classificacao = Vincular(plano.Classificacao);
            });
    }

    /// <summary>Define o formulário do código declarado; o que nasce com <paramref name="itensDaCriacao"/> nasce com eles, numa operação só.</summary>
    public Result DefinirFormulario(
        FormularioDeclarado declarado, string? titulo, IReadOnlyList<PaginaDoFormulario> paginas,
        IReadOnlyList<DadoColetado>? itensDaCriacao, RegrasDeEnvioDoFormulario envio, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        ArgumentNullException.ThrowIfNull(declarado);
        ArgumentNullException.ThrowIfNull(paginas);

        return Editar(() => RegrasDosFormularios.PlanejarDefinicao(Declaracao(), declarado, titulo, paginas, itensDaCriacao, catalogo, posicoes),
            plano => { plano.DeclararEnvio(envio); Aplicar(plano); });
    }

    /// <summary>Remove o formulário do código, com os itens e os termos dele.</summary>
    public Result RemoverFormulario(CodigoDoFormulario codigo, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(codigo);

        return Editar(() => RegrasDosFormularios.PlanejarRemocao(Declaracao(), codigo, catalogo), mudanca => AplicarMudanca(mudanca));
    }

    public Result AplicarModeloDeFormulario(CopiaDeModeloDeFormulario copia)
    {
        ArgumentNullException.ThrowIfNull(copia);

        return Editar(() => AplicacaoDeModeloDeFormulario.Planejar(Declaracao(), copia), plano => Aplicar(plano));
    }

    /// <summary>Substitui os termos exigidos pelo formulário do código.</summary>
    public Result DefinirTermosDoFormulario(CodigoDoFormulario codigo, IReadOnlyList<TermoExigidoFormulario> termos, CatalogoDosDadosCitados catalogo, PosicoesEnviadas posicoes)
    {
        ArgumentNullException.ThrowIfNull(posicoes);
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(catalogo);

        return Editar(() => RegrasDosFormularios.PlanejarTermos(Declaracao(), codigo, termos, catalogo, posicoes), mudanca => AplicarMudanca(mudanca));
    }

    /// <summary>O formulário do código, quando o processo o tem.</summary>
    public FormularioProcesso? FormularioDe(CodigoDoFormulario codigo) =>
        _formularios.FirstOrDefault(f => f.Codigo == codigo);

    /// <summary>Substitui o cronograma. O grafo de precedências é parâmetro: o domínio não consulta a Configuração.</summary>
    public Result DefinirCronogramaFases(
        IReadOnlyList<FaseCronograma> fases,
        IReadOnlyList<ArestaPrecedencia> precedencias,
        ConferenciasDasBancasPorChave conferencias)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(precedencias);
        ArgumentNullException.ThrowIfNull(conferencias);

        return Editar(
            () => RegrasDoCronograma.Planejar(Declaracao().ComConferenciasDasBancas(conferencias, null), fases, precedencias),
            plano => Aplicar(plano, conferencias, LugarDaBanca.Fase));
    }

    /// <summary>Substitui as regras de comprovação, conferindo a fase dos documentos no cronograma.</summary>
    public Result DefinirDocumentosExigidos(IReadOnlyList<RegraDeComprovacao> regrasSemGrupo)
    {
        ArgumentNullException.ThrowIfNull(regrasSemGrupo);

        return Editar(
            () => RegrasDasExigencias.Planejar(Declaracao(), regrasSemGrupo),
            mudanca => AplicarMudanca(mudanca));
    }

    /// <summary>
    /// Substitui os itens do formulário do código — quais dados ele coleta, em que ordem e sob qual
    /// pré-condição cada campo aparece — sem mexer nos dos outros formulários. Sem grupos informados, os do
    /// formulário ficam como estão; a lista vazia os remove. Editável só em rascunho.
    /// </summary>
    public Result DefinirDadosColetados(
        CodigoDoFormulario codigo, IReadOnlyList<DadoColetado> dadosColetados, CatalogoDosDadosCitados catalogo, IReadOnlyList<GrupoColetado>? grupos, PosicoesEnviadas enviadas)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(dadosColetados);

        return Editar(() => RegrasDaColeta.Planejar(Declaracao(), codigo, dadosColetados, grupos, catalogo, enviadas), mudanca => AplicarMudanca(mudanca));
    }

    public Result DefinirRegrasDerivacao(IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao)
    {
        ArgumentNullException.ThrowIfNull(regrasDerivacao);

        return Editar(
            () => RegrasDaColeta.ConferirDerivacoes(Declaracao(), regrasDerivacao, static posicao => $"[{posicao}].codigoDado").Com(regrasDerivacao),
            novas => Substituir(_regrasDerivacao, novas));
    }

    /// <summary>Define a âncora de <c>FAIXA_ETARIA</c>; nula é válida enquanto nenhuma exigência tem gatilho por idade.</summary>
    public Result DefinirReferenciaTemporalDados(ReferenciaTemporalDados? referencia) =>
        Editar(
            () => ReferenciaTemporalDosDados.RecusaDaFaseForaDoCronograma(Declaracao(), referencia).Com(referencia),
            nova => ReferenciaTemporalDados = nova);

    /// <summary>Declara ou troca o identificador legível; não há remoção, o certame sempre tem um.</summary>
    public Result DefinirIdentificadorLegivel(IdentificadorLegivel identificador)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identificador.Valor, nameof(identificador));

        return Editar(
            () => PlanejamentoDaEdicao.Livre(identificador),
            novo => Identidade = Identidade.ComIdentificadorLegivel(novo));
    }

    /// <summary>Redeclara a localidade (UNI-REQ-0111). A atribuição é incondicional: a igualdade considera só o código IBGE, e comparar antes descartaria a correção de um nome divergente.</summary>
    public Result DefinirLocalidade(LocalidadeRegente localidade) =>
        Editar(
            () => ContagemDePrazos.RecusaDaLocalidadeAusente(localidade).Com(localidade),
            nova => Localidade = nova);

    /// <summary>Declara a convenção de contagem dos prazos (UNI-REQ-0112), já resolvida contra o rol de regras.</summary>
    public Result DefinirAlgoritmoContagemPrazo(ReferenciaRegra algoritmo) =>
        Editar(
            () => ContagemDePrazos.RecusaDaConvencaoAusente(algoritmo).Com(algoritmo),
            nova => AlgoritmoContagemPrazo = nova);

    /// <summary>
    /// Publica o processo em rascunho (UNI-REQ-0019): confere a transição, abre
    /// a versão 1 a partir dos bytes canônicos que a Application produziu (o Domain não canonicaliza,
    /// ADR-0042) e transita a situação, tudo em memória e atomicamente.
    /// </summary>
    public Result<VersaoConfiguracao> Publicar(PedidoDeCongelamento pedido) =>
        AssumirVersaoEmitida(TransicoesDaVersao.Publicar(Id, Situacao, pedido));

    /// <summary>
    /// Retifica um processo publicado (ADR-0101/0103): emite o ato que emenda o ato criador da
    /// <paramref name="versaoAtual"/> e a sucede, e a versão anterior fica intocada.
    /// </summary>
    /// <param name="versaoAtual">A versão corrente, carregada pelo handler: <see cref="VersaoConfiguracao"/> é agregado próprio.</param>
    /// <param name="motivo">Justificativa obrigatória do ato (ADR-0101).</param>
    public Result<VersaoConfiguracao> Retificar(PedidoDeCongelamento pedido, VersaoConfiguracao versaoAtual, string motivo) =>
        AssumirVersaoEmitida(TransicoesDaVersao.Retificar(Id, Situacao, pedido, versaoAtual, motivo));

    private Result<VersaoConfiguracao> AssumirVersaoEmitida(Result<VersaoEmitida> emissao)
    {
        if (emissao.IsFailure) return Result<VersaoConfiguracao>.Failure(emissao.Error!);

        Situacao = SituacaoDoProcessoSeletivo.Publicado;
        AddDomainEvent(emissao.Value!.Evento);
        return Result<VersaoConfiguracao>.Success(emissao.Value.Versao);
    }

    /// <summary>
    /// Aplica períodos e exigências antes de conferir e congelar a versão nova, preservando as partes mantidas.
    /// </summary>
    /// <exception cref="InvalidOperationException">Alguma chave não é de nenhuma fase ou etapa do processo.</exception>
    public Result AplicarDocumentoDaRetificacao(PlanoDaRetificacao plano)
    {
        ArgumentNullException.ThrowIfNull(plano);

        return ExecucaoDaEdicao.PlanejarEAplicar(
            Situacao.RecusaDeRetificacaoForaDoPublicado(),
            () => plano.Planejar(Declaracao()),
            planejado =>
            {
                plano.RetirarBancas(_identidadesDasBancas);
                Aplicar(planejado, plano.ConferenciasDasBancas(_identidadesDasBancas));
                ManifestacaoDeInteresse = plano.Manifestacao ?? ManifestacaoDeInteresse;
                AplicarPreenchimentoDaRetificacao(plano.Preenchimento);
                if (plano.OrdemDeAlocacao is not null) Classificacao?.RetificarOrdemDeAlocacao(plano.OrdemDeAlocacao);
            });
    }

    private void AplicarPreenchimentoDaRetificacao(PreenchimentoDasVagas? preenchimento)
    {
        if (preenchimento is null) return;
        (Preenchimento, Cascata) = (Vincular(preenchimento), null);
    }

    /// <summary>
    /// O que impede mutar a configuração por dimensão agora, ou nulo: só o rascunho edita, e o processo publicado muda
    /// por retificação, que traz o documento inteiro. Os handlers a antecipam antes de validar o payload, porque a recusa
    /// de estado precede a regra de negócio; cada operação a repete por dentro.
    /// </summary>
    public DomainError? MutacaoBloqueada() => Situacao.RecusaDeEdicaoForaDoRascunho();

    /// <summary>
    /// O protocolo de edição (ADR-0125 §5): a guarda de mutação, o plano calculado sem efeito e a aplicação do plano.
    /// A aplicação só roda com o plano aprovado e nunca falha.
    /// </summary>
    private Result Editar<TPlano>(Func<Result<TPlano>> planejar, Action<TPlano> aplicar) => ExecucaoDaEdicao.PlanejarEAplicar(MutacaoBloqueada(), planejar, aplicar);

    private void Aplicar(IPlanoDaEdicao plano, ConferenciasDasBancasPorChave? conferencias = null, LugarDaBanca? lugar = null)
    {
        plano.AtualizarPartes();
        AplicarMudanca(plano.Mudanca, conferencias, lugar);
    }

    private void AplicarMudanca(MudancaDaConfiguracao mudanca, ConferenciasDasBancasPorChave? conferencias = null, LugarDaBanca? lugar = null)
    {
        mudanca.Etapas.AplicarEm(_etapas, Id);
        mudanca.CronogramaFases.AplicarEm(_cronogramaFases, Id);
        mudanca.DocumentosExigidos.AplicarEm(_documentosExigidos, Id);
        mudanca.RegrasDeComprovacao.AplicarEm(_regrasDeComprovacao, Id);
        TrocarColeta(mudanca);
        mudanca.DistribuicaoVagas.AplicarEm(_distribuicaoVagas, Id);
        mudanca.CriteriosDesempate.AplicarEm(_criteriosDesempate, Id);
        PlanoDasIdentidadesDasBancas.Conciliar(_identidadesDasBancas, _cronogramaFases, _etapas, (conferencias ?? new([])).Com(ConferenciasDasBancasPorChave.DasIdentidades(_identidadesDasBancas)), lugar).AplicarEm(_identidadesDasBancas, Id);
    }

    private void TrocarColeta(MudancaDaConfiguracao mudanca)
    {
        mudanca.Campos.AplicarEm(_campos, Id);
        mudanca.GruposColetados.AplicarEm(_gruposColetados, Id);
        mudanca.Formularios.AplicarEm(_formularios, Id);
        mudanca.TermosExigidos.AplicarEm(_termosExigidos, Id);
        mudanca.OpcoesDeclaradas.AplicarEm(_opcoesDeclaradas, Id);
        mudanca.LimitesDeEscolhas.AplicarEm(_limitesDeEscolhas, Id);
        mudanca.RegrasDerivacao.AplicarEm(_regrasDerivacao, Id);
    }

    private void SubstituirCadastroDeReserva(CadastroDeReservaPorChamada declarado)
    {
        _cadastroDeReserva.Clear();
        _cadastroDeReserva.AddRange(declarado.Chamadas);
    }

    private T? Vincular<T>(T? parte)
        where T : class, IParteDoProcesso
    {
        parte?.VincularProcesso(Id);
        return parte;
    }

    private void Substituir<T>(List<T> lista, IEnumerable<T> novas)
        where T : class, IParteDoProcesso =>
        Troca.Substituindo(lista, novas).AplicarEm(lista, Id);
}

namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As seções do agregado em que uma pendência estrutural pode aparecer — o conjunto fechado
/// que <see cref="ItemConformidade.Dimensao"/> usa.
/// </summary>
/// <remarks>
/// <para>
/// A dimensão diz <b>onde</b> corrigir; o código do item diz <b>o que</b>. É o que permite a
/// um cliente levar quem publica até a seção certa do editor sem comparar frases em
/// português — uma tabela de mensagens no frontend quebraria na primeira vez que a redação
/// mudasse.
/// </para>
/// <para>
/// São seções do <b>agregado</b>, não da interface. Nenhuma delas carrega rota, aba ou
/// qualquer nome de tela: a mesma dimensão precisa servir a um editor web, a um relatório e
/// a quem lê a resposta pelo terminal.
/// </para>
/// </remarks>
public static class DimensaoConformidade
{
    public const string Identificacao = "identificacao";
    public const string AtendimentoEspecializado = "atendimento_especializado";
    public const string DistribuicaoVagas = "distribuicao_vagas";
    public const string Classificacao = "classificacao";
    public const string Cronograma = "cronograma";

    /// <summary>
    /// As etapas pontuadas do processo: o que a etapa declara de si mesma, como a escala em que
    /// a nota dela é lançada. Distinta do cronograma, que diz quando a etapa acontece.
    /// </summary>
    public const string Etapas = "etapas";
    public const string TaxaInscricao = "taxa_inscricao";
    public const string ExigenciasDocumentais = "exigencias_documentais";
    public const string PreenchimentoDasVagas = "preenchimento_das_vagas";
    public const string CascataRemanejamento = "cascata_remanejamento";
    public const string ColetaDeDados = "coleta_de_dados";
    public const string Fada = "fada";
    public const string Desempate = "desempate";
    public const string ProvaPresencial = "prova_presencial";
    public const string ImportacaoDoResultado = "importacao_do_resultado";

    /// <summary>
    /// Os dados do processo que regem a contagem dos prazos de recurso — a localidade cujo
    /// calendário se aplica e a convenção de contagem declarada. Não é o cronograma: a fase
    /// pode estar inteiramente coerente e a contagem continuar indeterminada.
    /// </summary>
    public const string ContagemDePrazos = "contagem_de_prazos";

    public const string Divulgacao = "divulgacao";
    public const string CadastroDeReserva = "cadastro_de_reserva";
    public const string ManifestacaoDeInteresse = "manifestacao_de_interesse";

    private static readonly Dictionary<string, string> BlocosDoDocumento = new(StringComparer.Ordinal)
    {
        [Identificacao] = "identificacao",
        [ContagemDePrazos] = "identificacao",
        [AtendimentoEspecializado] = "atendimento",
        [DistribuicaoVagas] = "distribuicaoVagas",
        [Classificacao] = "classificacao",
        [Desempate] = "classificacao",
        [Cronograma] = "cronograma",
        [Etapas] = "etapas",
        [TaxaInscricao] = "taxaDeInscricao",
        [ExigenciasDocumentais] = "documentosExigidos",
        [CascataRemanejamento] = "ordemDeRemanejamento",
        [PreenchimentoDasVagas] = "preenchimentoDasVagas",
        [ColetaDeDados] = "coleta",
        [Fada] = "fada",
        [ProvaPresencial] = "provaPresencial",
        [ImportacaoDoResultado] = "importacao",
        [Divulgacao] = "divulgacao",
        [CadastroDeReserva] = "cadastroDeReserva",
        [ManifestacaoDeInteresse] = "manifestacaoDeInteresse",
    };

    private static readonly Dictionary<string, string> DimensoesDosBlocos = new(StringComparer.Ordinal)
    {
        ["identificacao"] = Identificacao,
        ["divulgacao"] = Divulgacao,
        ["cadastroDeReserva"] = CadastroDeReserva,
        ["manifestacaoDeInteresse"] = ManifestacaoDeInteresse,
        ["importacao"] = ImportacaoDoResultado,
        ["taxaDeInscricao"] = TaxaInscricao,
        ["ordemDeRemanejamento"] = CascataRemanejamento,
        ["preenchimentoDasVagas"] = PreenchimentoDasVagas,
        ["atendimento"] = AtendimentoEspecializado,
        ["fada"] = Fada,
        ["provaPresencial"] = ProvaPresencial,
        ["opcoesDeCurso"] = DistribuicaoVagas,
        ["distribuicaoVagas"] = DistribuicaoVagas,
        ["formularios"] = ColetaDeDados,
        ["coleta"] = ColetaDeDados,
        ["motivosDeDecisao"] = Cronograma,
        ["classificacao"] = Classificacao,
        ["cronograma"] = Cronograma,
        ["etapas"] = Etapas,
        ["documentosExigidos"] = ExigenciasDocumentais,
    };

    private static readonly Dictionary<string, string> NomesDasDimensoes = new(StringComparer.Ordinal)
    {
        [Identificacao] = "Identificação",
        [ContagemDePrazos] = "Contagem de prazos",
        [AtendimentoEspecializado] = "Atendimento especializado",
        [DistribuicaoVagas] = "Distribuição de vagas",
        [Classificacao] = "Classificação",
        [Desempate] = "Desempate",
        [Cronograma] = "Cronograma",
        [Etapas] = "Etapas",
        [TaxaInscricao] = "Taxa de inscrição",
        [ExigenciasDocumentais] = "Documentos exigidos",
        [CascataRemanejamento] = "Ordem de remanejamento",
        [PreenchimentoDasVagas] = "Preenchimento das vagas",
        [ColetaDeDados] = "Formulário de inscrição",
        [Fada] = "Fator de Atenuação das Desigualdades de Acesso",
        [ProvaPresencial] = "Prova presencial",
        [ImportacaoDoResultado] = "Importação do resultado",
        [Divulgacao] = "Divulgação",
        [CadastroDeReserva] = "Cadastro de reserva",
        [ManifestacaoDeInteresse] = "Manifestação de interesse",
    };

    /// <summary>O nome legível da dimensão de conformidade.</summary>
    public static string Nome(string dimensao) =>
        dimensao is not null && NomesDasDimensoes.TryGetValue(dimensao, out string? nome)
            ? nome
            : throw new ArgumentOutOfRangeException(nameof(dimensao), dimensao, "Dimensão de conformidade desconhecida.");

    private static readonly Dictionary<string, string> DimensoesDosCampos = new(StringComparer.Ordinal)
    {
        ["/identificacao/localidadeCodigoIbge"] = ContagemDePrazos,
        ["/identificacao/algoritmoContagemPrazo"] = ContagemDePrazos,
    };

    internal static IEnumerable<string> DimensoesDoDocumento => DimensoesDosBlocos.Values.Concat(DimensoesDosCampos.Values);

    /// <summary>
    /// A dimensão da parte que a leitura recusou, pelo bloco raiz do ponteiro do documento. Em <c>identificacao</c> decide
    /// o campo: a localidade e a convenção de contagem pertencem à contagem de prazos.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">O ponteiro não aponta um bloco conhecido do documento.</exception>
    public static string DoBlocoDoDocumento(string? ponteiro)
    {
        string bloco = BlocoDoPonteiro(ponteiro);

        foreach ((string campo, string dimensaoDoCampo) in DimensoesDosCampos)
        {
            if (ponteiro is not null && ponteiro.StartsWith(campo, StringComparison.Ordinal))
            {
                return dimensaoDoCampo;
            }
        }

        return DimensoesDosBlocos.TryGetValue(bloco, out string? dimensao)
            ? dimensao
            : throw new ArgumentOutOfRangeException(nameof(ponteiro), ponteiro, "Bloco do documento desconhecido.");
    }

    internal static string BlocoDoPonteiro(string? ponteiro) =>
        (ponteiro ?? string.Empty).TrimStart('/').Split('/', 2)[0];

    /// <summary>O bloco do documento de configuração em que a pendência da dimensão se corrige.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A dimensão não é uma das conhecidas.</exception>
    public static string BlocoDoDocumento(string dimensao) =>
        dimensao is not null && BlocosDoDocumento.TryGetValue(dimensao, out string? bloco)
            ? bloco
            : throw new ArgumentOutOfRangeException(nameof(dimensao), dimensao, "Dimensão de conformidade desconhecida.");
}

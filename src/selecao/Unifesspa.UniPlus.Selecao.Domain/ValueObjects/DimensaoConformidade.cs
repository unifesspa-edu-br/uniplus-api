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
        [PreenchimentoDasVagas] = "preenchimentoDasVagas",
        [ColetaDeDados] = "coleta",
        [Fada] = "fada",
        [ProvaPresencial] = "provaPresencial",
        [ImportacaoDoResultado] = "importacao",
        [Divulgacao] = "divulgacao",
        [CadastroDeReserva] = "cadastroDeReserva",
        [ManifestacaoDeInteresse] = "manifestacaoDeInteresse",
    };

    private static readonly Dictionary<string, ParteDoDocumento> PartesDoDocumento = new(StringComparer.Ordinal)
    {
        ["identificacao"] = new(Identificacao, "Identificação"),
        ["divulgacao"] = new(Divulgacao, "Divulgação"),
        ["cadastroDeReserva"] = new(CadastroDeReserva, "Cadastro de reserva"),
        ["manifestacaoDeInteresse"] = new(ManifestacaoDeInteresse, "Manifestação de interesse"),
        ["importacao"] = new(ImportacaoDoResultado, "Importação do resultado"),
        ["taxaDeInscricao"] = new(TaxaInscricao, "Taxa de inscrição"),
        ["preenchimentoDasVagas"] = new(PreenchimentoDasVagas, "Preenchimento das vagas"),
        // A retificação retira a ordem antiga, que trata do mesmo assunto do preenchimento.
        ["ordemDeRemanejamento"] = new(PreenchimentoDasVagas, "Preenchimento das vagas"),
        ["atendimento"] = new(AtendimentoEspecializado, "Atendimento especializado"),
        ["fada"] = new(Fada, "Fator de Atenuação das Desigualdades de Acesso"),
        ["provaPresencial"] = new(ProvaPresencial, "Prova presencial"),
        ["opcoesDeCurso"] = new(DistribuicaoVagas, "Opções de curso"),
        ["distribuicaoVagas"] = new(DistribuicaoVagas, "Distribuição de vagas"),
        ["formularios"] = new(ColetaDeDados, "Formulários"),
        ["coleta"] = new(ColetaDeDados, "Coleta de dados"),
        ["motivosDeDecisao"] = new(Cronograma, "Motivos de decisão"),
        ["classificacao"] = new(Classificacao, "Classificação"),
        ["cronograma"] = new(Cronograma, "Cronograma"),
        ["etapas"] = new(Etapas, "Etapas"),
        ["documentosExigidos"] = new(ExigenciasDocumentais, "Documentos exigidos"),
    };

    private static readonly Dictionary<string, ParteDoDocumento> DimensoesDosCampos = new(StringComparer.Ordinal)
    {
        ["/identificacao/localidadeCodigoIbge"] = new(ContagemDePrazos, "Contagem de prazos"),
        ["/identificacao/algoritmoContagemPrazo"] = new(ContagemDePrazos, "Contagem de prazos"),
    };

    /// <summary>
    /// A dimensão da parte que a leitura recusou, pelo bloco raiz do ponteiro do documento. Em <c>identificacao</c> decide
    /// o campo: a localidade e a convenção de contagem pertencem à contagem de prazos.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">O ponteiro não aponta um bloco conhecido do documento.</exception>
    public static string DoBlocoDoDocumento(string? ponteiro) => ParteDoPonteiro(ponteiro).Dimensao;

    /// <summary>O nome legível da parte do documento que mudou, pelo ponteiro do bloco raiz.</summary>
    /// <exception cref="ArgumentOutOfRangeException">O ponteiro não aponta um bloco conhecido do documento.</exception>
    public static string NomeDaParte(string? ponteiro) => ParteDoPonteiro(ponteiro).Nome;

    internal static string BlocoDoPonteiro(string? ponteiro) =>
        (ponteiro ?? string.Empty).TrimStart('/').Split('/', 2)[0];

    /// <summary>O bloco do documento de configuração em que a pendência da dimensão se corrige.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A dimensão não é uma das conhecidas.</exception>
    public static string BlocoDoDocumento(string dimensao) =>
        dimensao is not null && BlocosDoDocumento.TryGetValue(dimensao, out string? bloco)
            ? bloco
            : throw new ArgumentOutOfRangeException(nameof(dimensao), dimensao, "Dimensão de conformidade desconhecida.");

    private static ParteDoDocumento ParteDoPonteiro(string? ponteiro)
    {
        string bloco = BlocoDoPonteiro(ponteiro);

        foreach ((string campo, ParteDoDocumento parteDoCampo) in DimensoesDosCampos)
        {
            if (ponteiro is not null && ponteiro.StartsWith(campo, StringComparison.Ordinal))
            {
                return parteDoCampo;
            }
        }

        return PartesDoDocumento.TryGetValue(bloco, out ParteDoDocumento? parte)
            ? parte
            : throw new ArgumentOutOfRangeException(nameof(ponteiro), ponteiro, "Bloco do documento desconhecido.");
    }

    private sealed record ParteDoDocumento(string Dimensao, string Nome);
}

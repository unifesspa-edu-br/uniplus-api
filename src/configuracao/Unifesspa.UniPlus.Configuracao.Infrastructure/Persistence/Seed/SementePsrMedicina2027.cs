namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using System.Globalization;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed.SqlDaSemente;

/// <summary>
/// A configuração do Processo Seletivo Regular Unificado de Medicina 2027 que existe ao subir o
/// sistema: o tipo de processo, os termos de consentimento da inscrição e os dados do candidato que
/// os formulários dele coletam e que o catálogo de sistema não tem.
/// </summary>
/// <remarks>
/// <para>
/// É dado administrado — depois de semeado, edita-se pelas telas de administração —, gravado direto
/// no banco por decisão do líder técnico, para o processo real estar disponível
/// sem cadastro manual em cada ambiente. Cada linha é construída pelas factories do domínio: o que o
/// domínio recusaria derruba a preparação do banco em vez de gravar dado que a API não aceita.
/// </para>
/// <para>
/// Os identificadores são fixos, para a inserção ser idempotente e as chaves estrangeiras baterem
/// em todo ambiente; o prefixo é próprio, distinto do <c>fa70…</c> dos dados de sistema. O
/// conteúdo que o PO ainda não confirmou — valores dos domínios e textos dos termos — é proposta, e a
/// confirmação chega pela tela.
/// </para>
/// </remarks>
public static class SementePsrMedicina2027
{
    /// <summary>O tipo de processo do edital de Medicina.</summary>
    public const string TipoProcessoCodigo = "REGULAR_UNIFICADO";

    /// <summary>O identificador fixo do tipo de processo semeado.</summary>
    public static Guid TipoProcessoId => Id(TabelaTipoProcesso, 1);

    private const string PontoInscricao = "INSCRICAO";
    private const string PontoHabilitacao = "HABILITACAO";

    internal static DeclaracaoDaSemente Declaracao { get; } = new(
        "do PSR Medicina 2027", "semente-psr-medicina-2027", new DateTimeOffset(2026, 10, 5, 0, 0, 0, TimeSpan.Zero));

    private const HipoteseLegalTratamento HipoteseLegal = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    private const string FinalidadeDoFator =
        "Concessão do Fator de Atenuação das Desigualdades de Acesso previsto no edital do processo seletivo.";
    private const string FinalidadeDoAtendimento = DadoCandidatoSeed.FinalidadeAtendimento;
    private const string FinalidadeDaEscolaridade = DadoCandidatoSeed.FinalidadeReservaDeVagas;
    private const string FinalidadeDaHabilitacao = DadoCandidatoSeed.FinalidadeRequisitos;
    private const string FinalidadeDaFamilia = DadoCandidatoSeed.FinalidadeComposicaoFamiliar;

    /// <summary>
    /// O identificador fixo da linha <paramref name="n"/> da tabela <paramref name="tabela"/>; cada
    /// tabela tem o seu segmento, para uma identidade nunca se repetir entre tabelas.
    /// </summary>
    private static Guid Id(int tabela, int n) =>
        Guid.Parse($"5e3d{tabela:D4}-0000-7000-8000-{n:D12}", CultureInfo.InvariantCulture);

    private const int TabelaTipoProcesso = 1;
    private const int TabelaTermo = 2;
    private const int TabelaVersaoDoTermo = 3;
    private const int TabelaDado = 4;
    private const int TabelaValor = 5;
    private const int TabelaModelo = 6;

    /// <summary>
    /// O modelo do formulário de inscrição de processo PSR sem prova, como o de Medicina, que classifica
    /// pela nota do ENEM: não pergunta por atendimento especializado, que serve à realização da prova.
    /// </summary>
    public const string ModeloDeInscricaoSemProva = "PSR_INSCRICAO_SEM_PROVA";

    /// <summary>
    /// O modelo do formulário de inscrição de processo PSR com prova: traz o atendimento especializado
    /// nas etapas presenciais e os documentos que o comprovam.
    /// </summary>
    public const string ModeloDeInscricaoComProva = "PSR_INSCRICAO_COM_PROVA";

    /// <summary>O modelo do formulário de habilitação de Medicina.</summary>
    public const string ModeloDeHabilitacao = "PSR_MEDICINA_2027_HABILITACAO";

    /// <summary>
    /// O código da condição de atendimento "outra condição específica" do vocabulário do INEP, que o
    /// processo que aplica o modelo de inscrição oferta e cuja escolha pede a descrição da condição.
    /// </summary>
    public const string CondicaoForaDaLista = "OUTRA_CONDICAO";

    /// <summary>
    /// O máximo de caracteres da descrição da condição de atendimento que não consta da lista: ela diz
    /// qual é a condição, e o atendimento de que se precisa vai para o laudo.
    /// </summary>
    public const int LimiteDaDescricaoDaOutraCondicao = 120;

    /// <summary>
    /// O caminho do Fator de Atenuação de quem concluiu o ensino médio por certificação: o município
    /// em que cursou pelo menos um ano do ensino médio, ou o município em que residiu no período que o
    /// edital fixa.
    /// </summary>
    public const string CaminhoPeloEnsinoMedio = "ENSINO_MEDIO";

    /// <inheritdoc cref="CaminhoPeloEnsinoMedio"/>
    public const string CaminhoPelaResidencia = "RESIDENCIA";

    private static TermoDaSemente Termo(int n, string nome, string texto, string baseLegal) =>
        new(Id(TabelaTermo, n), Id(TabelaVersaoDoTermo, n), nome, texto, baseLegal);

    /// <summary>Os termos que a inscrição de Medicina exige (edital, item 1.10). Os textos são proposta.</summary>
    public static IReadOnlyList<TermoDaSemente> Termos { get; } =
    [
        Termo(1, "Uso das notas do ENEM e dos dados da inscrição",
            "Autorizo a Unifesspa a utilizar meus resultados no Exame Nacional do Ensino Médio (ENEM), nas edições admitidas pelo edital, e os dados que informo nesta inscrição, exclusivamente para as finalidades deste processo seletivo.",
            "Lei nº 13.709/2018 (LGPD), art. 7º, inciso I; edital do processo seletivo."),
        Termo(2, "Concordância com as normas do edital",
            "Declaro que li e concordo com as normas do edital deste processo seletivo e que as informações que presto são verdadeiras, sob as penas da lei.",
            "Edital do processo seletivo."),
        Termo(3, "Autorização de consulta ao Banco Central",
            "Autorizo a Unifesspa a consultar, junto ao Banco Central do Brasil, as informações financeiras em meu nome e no dos membros da minha composição familiar, para a verificação da renda que declaro ao concorrer às vagas reservadas por critério de renda.",
            "Lei nº 12.711/2012; Lei nº 13.709/2018 (LGPD), art. 7º, inciso I; edital do processo seletivo."),
    ];

    /// <summary>
    /// O que constrói um dado pelas factories do domínio, com o identificador fixo e os valores dele.
    /// O agregado recebe o catálogo dos dados já construídos, porque confere o dado de membro.
    /// </summary>
    internal sealed record DadoDaSemente(
        int N,
        Func<CatalogoDeDados, Result<DadoCandidato>> Construir,
        IReadOnlyList<(string Codigo, string Descricao)> Valores);

    private static (string, string)[] Sem() => [];

    /// <summary>Os dados que os formulários de Medicina coletam e que o catálogo de sistema não tem.</summary>
    private static IReadOnlyList<DadoDaSemente> Dados { get; } =
    [
        // Inscrição: o Fator de Atenuação das Desigualdades de Acesso, pedido pelo candidato que cursou
        // pelo menos um ano do ensino médio num município da área ou, se concluiu por certificação,
        // residiu num deles no período que o edital fixa (itens 1.5, 1.6 e 13). O endereço atual não
        // conta. Quem recebe o acréscimo é a configuração do processo que decide, citando o pedido.
        new(11, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("SOLICITA_FATOR_ATENUACAO", "Solicita o Fator de Atenuação das Desigualdades de Acesso", "Se o candidato pede o Fator de Atenuação das Desigualdades de Acesso previsto no edital."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDoFator, HipoteseLegal)),
            Sem()),
        new(13, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("MUNICIPIO_RESIDENCIA_FATOR_ATENUACAO", "Município de residência para o Fator de Atenuação das Desigualdades de Acesso", "O município da área de abrangência do edital em que o candidato residiu no período que o edital fixa, entre os que o edital lista."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.MunicipiosDoFada, null, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDoFator, HipoteseLegal)),
            Sem()),
        new(16, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("MUNICIPIO_ENSINO_MEDIO_FATOR_ATENUACAO", "Município do ensino médio para o Fator de Atenuação das Desigualdades de Acesso", "O município da área de influência do edital em que o candidato cursou pelo menos um ano do ensino médio, entre os que o edital lista."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.MunicipiosDoFada, null, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDoFator, HipoteseLegal)),
            Sem()),
        new(17, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("CAMINHO_FATOR_ATENUACAO", "Caminho do Fator de Atenuação das Desigualdades de Acesso", "Por qual vínculo com a área do edital pede o Fator de Atenuação das Desigualdades de Acesso quem concluiu o ensino médio por certificação: o ensino médio cursado ou a residência no período."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDoFator, HipoteseLegal)),
            [(CaminhoPeloEnsinoMedio, "Cursei pelo menos um ano do ensino médio na área"),
             (CaminhoPelaResidencia, "Tenho certificação e residi na área no período do edital")]),

        // Inscrição: o pedido de atendimento especializado nas etapas presenciais, que abre as
        // perguntas da condição e do recurso, e a descrição da condição que não consta da lista.
        // A saúde que a resposta pode revelar faz dos dois um dado sensível.
        new(14, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("SOLICITA_ATENDIMENTO_ESPECIALIZADO", "Solicita atendimento especializado", "Se o candidato pede atendimento especializado em alguma etapa presencial do processo seletivo."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, FinalidadeDoAtendimento, HipoteseLegal)),
            Sem()),
        new(15, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("DESCRICAO_OUTRA_CONDICAO_ATENDIMENTO", "Descrição da outra condição de atendimento", "A condição específica, que não consta da lista, pela qual o candidato pede atendimento especializado."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, PontoInscricao, EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, FinalidadeDoAtendimento, HipoteseLegal)),
            Sem()),

        // Habilitação: o que o edital pede de quem é convocado (itens 9.16, 9.21 e 9.24).
        new(6, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("CERTIFICADO_EM_EMITIDO", "Certificado de conclusão do ensino médio já emitido", "Se o certificado de conclusão do ensino médio já foi emitido. Sem ele, a habilitação pede a declaração de conclusão e o termo de responsabilidade."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, PontoHabilitacao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDaHabilitacao, HipoteseLegal)),
            Sem()),
        new(7, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("HABILITACAO_POR_PROCURADOR", "Habilitação feita por procurador", "Se a habilitação é feita por procurador, que apresenta a procuração e o próprio documento de identificação."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, PontoHabilitacao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDaHabilitacao, HipoteseLegal)),
            Sem()),
        new(8, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("VINCULO_OUTRA_IES_PUBLICA_OU_PROUNI", "Vínculo com outra instituição pública de ensino superior ou com o ProUni", "Se o candidato tem matrícula ativa em outra instituição pública de ensino superior ou é bolsista do ProUni."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, PontoHabilitacao, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, FinalidadeDaHabilitacao, HipoteseLegal)),
            Sem()),

        // Habilitação: a categoria de renda de cada membro da composição familiar (edital, item
        // 9.39.2) e as categorias presentes na família, que os documentos de renda citam.
        new(9, _ => CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("CATEGORIA_RENDA_MEMBRO_FAMILIA", "Categoria de renda", "As fontes de renda do membro da composição familiar, que definem os documentos de renda que ele apresenta."),
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.MembroGrupo, ClassificacaoDeProtecao.Pessoal, FinalidadeDaFamilia, HipoteseLegal)),
            [("ASSALARIADO", "Assalariado"), ("ATIVIDADE_RURAL", "Atividade rural"),
             ("APOSENTADO_OU_PENSIONISTA", "Aposentado ou pensionista"),
             ("AUTONOMO_OU_PROFISSIONAL_LIBERAL", "Autônomo ou profissional liberal"),
             ("ALUGUEL_OU_ARRENDAMENTO", "Renda de aluguel ou arrendamento"), ("SEM_RENDA", "Sem renda"),
             ("DESEMPREGADO", "Desempregado")]),
        new(10, catalogo => CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda presentes na família", "As categorias de renda que aparecem entre os membros da composição familiar, calculadas a partir das respostas de cada membro."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            catalogo,
            new DefinicaoDoDado(null, null, null, null, PontoHabilitacao, null, ClassificacaoDeProtecao.Pessoal, FinalidadeDaFamilia, HipoteseLegal)),
            Sem()),
    ];

    /// <summary>
    /// Os comandos SQL que gravam o tipo de processo, os termos e os dados, na ordem das chaves
    /// estrangeiras. Cada inserção ignora a linha que já existe: reaplicar não duplica nem altera.
    /// </summary>
    internal static IReadOnlyList<ComandoDaSemente> ComandosDoTipoTermosEDados() =>
    [
        ComandoDaSemente.SemItem(ComandoDoTipoProcesso()),
        .. Termos.SelectMany(static t => SqlDaSemente.ComandosDoTermo(t, Declaracao)),
        .. ComandosDosDados(Dados).Select(ComandoDaSemente.SemItem),
    ];

    /// <summary>
    /// Os comandos que gravam os dados e os valores deles, construídos pelas factories do domínio:
    /// o dado ou o valor que o domínio recusa lança, em vez de virar linha que a API não aceita.
    /// </summary>
    internal static IReadOnlyList<string> ComandosDosDados(IReadOnlyList<DadoDaSemente> dados) =>
    [
        .. Construir(dados).Where(static c => c.Dado.Codigo != "CATEGORIA_RENDA_MEMBRO_FAMILIA").SelectMany(static c =>
            new[] { ComandoDoDado(Id(TabelaDado, c.Semente.N), c.Dado) }.Concat(c.Dado.ValoresDominioDeclarados.Select((valor, i) =>
                ComandoDoValor(Id(TabelaValor, (c.Semente.N * 100) + i + 1), Id(TabelaDado, c.Semente.N), valor)))),
    ];

    /// <summary>Os dados construídos pelas factories do domínio, na ordem, cada um com os valores dele.</summary>
    private static List<(DadoDaSemente Semente, DadoCandidato Dado)> Construir(IReadOnlyList<DadoDaSemente> dados)
    {
        List<(DadoDaSemente, DadoCandidato)> construidos = [];
        foreach (DadoDaSemente semente in dados)
        {
            CatalogoDeDados catalogo = new([.. construidos.Select(static c => c.Item2)], []);
            DadoCandidato dado = Declaracao.Exigir(semente.Construir(catalogo), $"dado {semente.N}");
            AdicionarValores(dado, semente.Valores);
            construidos.Add((semente, dado));
        }

        return construidos;
    }

    private static void AdicionarValores(DadoCandidato dado, IReadOnlyList<(string Codigo, string Descricao)> valores)
    {
        for (int ordem = 0; ordem < valores.Count; ordem++)
        {
            (string codigo, string descricao) = valores[ordem];
            Declaracao.Exigir(dado.AdicionarValorDominio(codigo, descricao, ordem, ativo: true), $"valor {codigo} de {dado.Codigo}");
        }
    }

    /// <summary>
    /// Os comandos que gravam os modelos, ativos: a inscrição sem prova e com prova, que partem das
    /// mesmas partes e diferem só pelo atendimento especializado, e a habilitação. O conteúdo é construído pelos records do
    /// domínio e conferido por <see cref="ModeloFormulario.Criar"/> — estrutura, blocos pela declaração
    /// e grafo das regras —, e serializado pelo mesmo conversor que a aplicação usa para ler.
    /// </summary>
    /// <remarks>
    /// O modelo de inscrição é gravado com a seção dos dados básicos, mesclada como a escrita do
    /// modelo a mescla, para as regras dele poderem citar os dados básicos, como a cor ou raça.
    /// </remarks>
    internal static IReadOnlyList<ComandoDaSemente> ComandosDosModelos() =>
    [
        ComandoDoModelo(4, ModeloDeInscricaoSemProva, "Inscrição — PSR sem prova",
            "Formulário de inscrição do Processo Seletivo Regular Unificado sem aplicação de prova, que classifica pela nota do ENEM.",
            DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDoModelo.Mesclar(ModelosDaSementePsrMedicina2027.Inscricao(comProva: false), FormatosDoCatalogo()), DerivacoesDaInscricao),
        ComandoDoModelo(2, ModeloDeHabilitacao, "Habilitação — Medicina 2027",
            "Formulário de habilitação dos convocados no Processo Seletivo Regular Unificado de Medicina 2027.",
            new DeclaracaoDoFormulario(ServeAFaseDeInscricao: false, Obrigatorio: true), ModelosDaSementePsrMedicina2027.Habilitacao(),
            new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)),
        ComandoDoModelo(3, ModeloDeInscricaoComProva, "Inscrição — PSR com prova",
            "Formulário de inscrição do Processo Seletivo Regular Unificado com aplicação de prova, com o pedido de atendimento especializado nas etapas presenciais.",
            DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDoModelo.Mesclar(ModelosDaSementePsrMedicina2027.Inscricao(comProva: true), FormatosDoCatalogo()), DerivacoesDaInscricao),
    ];

    /// <summary>
    /// A inscrição cita o egresso de escola pública, que deriva da origem escolar, e a opção pelas
    /// cotas da lei, que deriva do egresso e da opção pelas vagas de escola pública.
    /// </summary>
    private static IReadOnlyDictionary<string, IReadOnlyCollection<string>> DerivacoesDaInscricao { get; } =
        DerivadosDoSistema.ComAsDoSistema(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            [OrigemEscolar.DadoEgresso] = [.. OrigemEscolar.DependenciasDoEgresso],
            [OpcaoPelasCotasDaLei.Dado] = [.. OpcaoPelasCotasDaLei.DependenciasDaOpcao],
        });

    /// <summary>
    /// O formato da resposta de cada dado de texto que o modelo de inscrição coleta, os de sistema e os
    /// desta semente, como a escrita do modelo o lê do catálogo.
    /// </summary>
    private static Dictionary<string, string> FormatosDoCatalogo() =>
        DadoCandidatoSeed.Itens
            .Where(static f => f.Formato is not null)
            .ToDictionary(static f => f.Codigo, static f => f.Formato!.Value.Codigo(), StringComparer.Ordinal)
            .Concat(VocabularioDoCatalogo.Formatos(Construir(Dados).Select(static c => c.Dado)))
            .ToDictionary(StringComparer.Ordinal);

    private static ComandoDaSemente ComandoDoModelo(
        int n, string codigo, string nome, string descricao, DeclaracaoDoFormulario declaracao, ConteudoDoModelo conteudo,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes)
    {
        ModeloFormulario modelo = Declaracao.Exigir(
            ModeloFormulario.Criar(codigo, new DescritivoDoModelo(nome, descricao, TipoProcessoCodigo), declaracao, conteudo, derivacoes), $"modelo {codigo}");
        Declaracao.Exigir(modelo.Ativar(), $"ativação do modelo {codigo}");
        return SqlDaSemente.ComandoDoModelo(Id(TabelaModelo, n), modelo, Declaracao);
    }

    private static string ComandoDoTipoProcesso()
    {
        TipoProcesso tipo = Declaracao.Exigir(TipoProcesso.Criar(TipoProcessoCodigo, "Processo Seletivo Regular Unificado", null), "tipo de processo");
        // O tipo de processo é reaproveitado pelo código quando o ambiente já o tem: os modelos o
        // citam pelo código, e nada depende do identificador dele.
        return Inserir("tipos_processo", "codigo",
            ("id", Uuid(TipoProcessoId)), ("codigo", Texto(tipo.Codigo)), ("nome", Texto(tipo.Nome)),
            ("descricao", Texto(tipo.Descricao)), ("ativo", Logico(tipo.Ativo)), ("created_at", Momento(Declaracao.Instante)));
    }

    private static string ComandoDoDado(Guid id, DadoCandidato dado) =>
        Inserir("dados_do_candidato", "id", [.. ColunasDoDado(id, dado), .. ColunasDaAprovacao(dado.Aprovacao)]);

    private static (string Coluna, string Valor)[] ColunasDoDado(Guid id, DadoCandidato dado) =>
    [
        ("id", Uuid(id)), ("codigo", Texto(dado.Codigo)), ("nome", Texto(dado.Nome)), ("descricao", Texto(dado.Descricao)),
        ("tipo", Texto(dado.Dominio.Codigo())),
        ("origem", Texto(dado.Origem.Codigo())),
        ("quantidade_de_valores", Texto(dado.Cardinalidade.Codigo())),
        ("fonte_das_opcoes", Texto(dado.FonteValores?.Codigo())),
        ("formato", Texto(dado.Formato?.Codigo())),
        ("fase_de_disponibilidade", Texto(dado.PontoResolucao)), ("fonte_do_valor", Texto(dado.Binding)),
        ("escopo", Texto(dado.Escopo.Codigo())),
        ("classificacao_protecao", Texto(ClassificacoesDeProtecao.ParaTokenCanonico(dado.ClassificacaoProtecao))),
        ("finalidade_tratamento", Texto(dado.FinalidadeTratamento)),
        ("hipotese_legal", Texto(dado.HipoteseLegal.Codigo())),
        ("semeado_pelo_sistema", Logico(dado.SemeadoPeloSistema)), ("ativo", Logico(dado.Ativo)), ("regras_padrao", "'[]'::jsonb"),
        ("dependencias", ListaDeTexto(dado.Dependencias)), ("created_at", Momento(Declaracao.Instante)),
    ];

    private static (string Coluna, string Valor)[] ColunasDaAprovacao(AprovacaoDaProtecao aprovacao) =>
    [
        ("protecao_situacao", Texto(SituacoesDaAprovacao.ParaTokenCanonico(aprovacao.Situacao))),
        ("protecao_ciclo", aprovacao.Ciclo.Numero.ToString(CultureInfo.InvariantCulture)),
        ("protecao_manifestacao_desfavoravel", Logico(aprovacao.ManifestacaoDesfavoravelVigente)),
        ("protecao_manifestacoes_no_ciclo", aprovacao.ManifestacoesNoCiclo.ToString(CultureInfo.InvariantCulture)),
    ];

    private static string ComandoDoValor(Guid id, Guid dadoId, DadoValorDominio valor) =>
        Inserir("opcoes_dos_dados", "id",
            ("id", Uuid(id)), ("dado_do_candidato_id", Uuid(dadoId)), ("codigo", Texto(valor.Codigo)),
            ("descricao", Texto(valor.Descricao)), ("ordem", valor.Ordem.ToString(CultureInfo.InvariantCulture)),
            ("ativo", Logico(valor.Ativo)), ("created_at", Momento(Declaracao.Instante)));
}

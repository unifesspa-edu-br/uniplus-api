namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Processo mínimo conforme às seis dimensões estruturais de
/// <c>ProcessoSeletivo.ItensEstruturaisDeConformidade</c> (etapas, atendimento especializado,
/// distribuição de vagas, classificação, cronograma de fases, taxa de inscrição)
/// — compartilhado pelos testes dos handlers que congelam (Publicar/Retificar),
/// que precisam de um processo que passe pelo gate estrutural antes de exercitar o gate
/// específico de cada teste.
/// </summary>
internal static class ProcessoSeletivoConformeBuilder
{
    public static readonly string HashFixo = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];

    private static FaseCronograma FaseDeResultadoFinal(
        IReadOnlyList<BancaRequerida> bancasRequeridas, RegraDeHomologacaoDasInscricoes? regraDeHomologacao = null, UnidadeResponsavelSnapshot? unidadeDaFase = null) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: unidadeDaFase ?? UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa() with { RegraDeHomologacao = regraDeHomologacao ?? HomologacaoDasInscricoesDeTeste.RegraSemCondicao() },
        [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), .. bancasRequeridas]).Value!;

    public static ProcessoSeletivo Criar(string nome, out Guid faseId) => Criar(nome, [], out faseId);

    public static ProcessoSeletivo CriarSemAtendimento(string nome) => Criar(nome, [], null, null, out _, comAtendimento: false);

    /// <summary>O processo conforme cuja fase do resultado final homologa as inscrições pela regra dada.</summary>
    public static ProcessoSeletivo Criar(string nome, RegraDeHomologacaoDasInscricoes regraDeHomologacao, out Guid faseId) =>
        Criar(nome, [], regraDeHomologacao, unidadeDaFase: null, out faseId);

    /// <summary>O processo conforme cuja fase do resultado final requer as bancas dadas.</summary>
    public static ProcessoSeletivo Criar(string nome, IReadOnlyList<BancaRequerida> bancasDaFase, out Guid faseId) =>
        Criar(nome, bancasDaFase, null, unidadeDaFase: null, out faseId);

    /// <summary>O processo conforme cuja fase do resultado final requer as bancas dadas e é conduzida pela unidade dada.</summary>
    public static ProcessoSeletivo Criar(
        string nome, IReadOnlyList<BancaRequerida> bancasDaFase, UnidadeResponsavelSnapshot unidadeDaFase, out Guid faseId) =>
        Criar(nome, bancasDaFase, null, unidadeDaFase, out faseId);

    private static ProcessoSeletivo Criar(
        string nome, IReadOnlyList<BancaRequerida> bancasDaFase, RegraDeHomologacaoDasInscricoes? regraDeHomologacao,
        UnidadeResponsavelSnapshot? unidadeDaFase, out Guid faseId, bool comAtendimento = true)
    {
        ProcessoSeletivo processo = NovoProcessoComDistribuicao(nome, comAtendimento);
        DefinirClassificacaoImportada(processo);

        FaseCronograma fase = FaseDeResultadoFinal(bancasDaFase, regraDeHomologacao, unidadeDaFase);
        processo.DefinirCronogramaFases([fase], [], ConferenciasDaFase(fase)).IsSuccess.Should().BeTrue();
        faseId = fase.Id;

        DefinirEtapaDaProvaObjetiva(processo);
        DefinirTaxaSemCobranca(processo);

        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        return processo;
    }

    private static ProcessoSeletivo NovoProcessoComDistribuicao(string nome, bool comAtendimento)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            nome, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

        if (comAtendimento)
        {
            processo.DefinirAtendimentoEspecializado(
                AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!)
                .IsSuccess.Should().BeTrue();
        }

        DefinirVagas(processo);
        return processo;
    }

    private static void DefinirVagas(ProcessoSeletivo processo)
    {
        processo.DefinirDistribuicaoVagas([DistribuicaoAmplaConcorrencia()], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        DefinirPreenchimento(processo);
    }

    internal static void DefinirPreenchimento(ProcessoSeletivo processo) =>
        processo.DefinirPreenchimentoDasVagas(new PreenchimentoDeclarado(
            new(RegraDoCatalogoCitada.De(RegrasDoCatalogoDeTeste.Ocupacao)),
            new(RegraDoCatalogoCitada.De(RegrasDoCatalogoDeTeste.Quadro)), null, ["AC"], [new("AC", null)]))
            .IsSuccess.Should().BeTrue();

    private static readonly RegraCatalogo OcupacaoDeDuasModalidades = RegrasDoPreenchimentoDeTeste.Gerar(
        TipoRegra.RegraOcupacaoVagas, JsonSerializer.Serialize(new { ordem_de_ocupacao = new[] { "AC", "LB_PPI" } }));
    private static readonly RegraCatalogo QuadroDeDuasModalidades = RegrasDoPreenchimentoDeTeste.Gerar(
        TipoRegra.RegraQuadroRemanejamento, JsonSerializer.Serialize(new { quadro_de_remanejamento = new[] { new { modalidade = "AC" }, new { modalidade = "LB_PPI" } } }));

    internal static IReadOnlyList<RegraCatalogo> RegrasDeDuasModalidades => [OcupacaoDeDuasModalidades, QuadroDeDuasModalidades];

    internal static void DefinirPreenchimentoDeDuasModalidades(ProcessoSeletivo processo) =>
        processo.DefinirPreenchimentoDasVagas(new PreenchimentoDeclarado(
            new(RegraDoCatalogoCitada.De(OcupacaoDeDuasModalidades)), new(RegraDoCatalogoCitada.De(QuadroDeDuasModalidades)),
            null, ["AC", "LB_PPI"], [new("AC", null), new("LB_PPI", null)])).IsSuccess.Should().BeTrue();

    private static void DefinirClassificacaoImportada(ProcessoSeletivo processo)
    {
        processo.DefinirClassificacao(
            ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
            {
                RegraCalculo = RegrasDoCatalogoDeTeste.ClassificacaoImportada.Referencia(),
                RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
            }).Value!).IsSuccess.Should().BeTrue();
    }

    private static void DefinirEtapaDaProvaObjetiva(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe("PROVA_OBJETIVA"), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
    }

    private static ConferenciasDasBancasPorChave ConferenciasDaFase(FaseCronograma fase) => new(
        fase.BancasRequeridas.Select(static banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));

    private static void DefinirTaxaSemCobranca(ProcessoSeletivo processo)
    {
        // Publicar sem declarar cobrança de taxa é recusado (CA-01).
        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo, regraDeDesempate: RegrasDoCatalogoDeTeste.MaiorIdade.Referencia());
    }

    public static ProcessoSeletivo Criar(string nome) => Criar(nome, out _);

    /// <summary>Uma oferta com as 40 vagas na ampla concorrência (AC).</summary>
    /// <summary>A distribuição só com a ampla concorrência, com a regra de aplicabilidade dada ou incondicional.</summary>
    public static ConfiguracaoDistribuicaoVagas DistribuicaoAmplaConcorrencia(
        PredicadoDnf? regraDeAplicabilidade = null,
        (string? Codigo, string? Rotulo)? grupoAreaEnem = null,
        Guid? ofertaCursoOrigemId = null)
    {
        ModalidadeSelecionada modalidade = ModalidadeDeAmplaConcorrencia(regraDeAplicabilidade);

        return ConfiguracaoDistribuicaoVagas.Criar(ofertaCursoOrigemId ?? Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { GrupoAreaEnem = grupoAreaEnem, OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static ModalidadeSelecionada ModalidadeDeAmplaConcorrencia(PredicadoDnf? regraDeAplicabilidade)
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, RegraDeAplicabilidade = regraDeAplicabilidade ?? PredicadoDnf.SemClausula, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        return modalidade;
    }

}

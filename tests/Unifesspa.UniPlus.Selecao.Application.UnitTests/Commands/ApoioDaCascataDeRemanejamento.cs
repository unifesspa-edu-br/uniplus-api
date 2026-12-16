namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDaCascataDeRemanejamento
{
    internal static readonly string HashFixo = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];

    internal static JsonElement Json(string raw)
    {
        using JsonDocument document = JsonDocument.Parse(raw);
        return document.RootElement.Clone();
    }

    internal static RegraCatalogo RegraCascataValida() => RegraCatalogo.Criar(
        CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", TipoRegra.CriterioRemanejamento,
        Json("""{"destinoFinalCodigo":"AC","ordens":[{"origem":"LB_PPI","destinos":["LB_Q","LB_PCD"]}]}"""),
        Json("[]"), "ADR-0120");

    internal static RegraCatalogo RegraComDuasOrigens() => RegraCatalogo.Criar(
        CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", TipoRegra.CriterioRemanejamento,
        Json("""{"destinoFinalCodigo":"AC","ordens":[{"origem":"LB_PPI","destinos":["LB_Q"]},{"origem":"LB_Q","destinos":["LB_PPI"]}]}"""),
        Json("[]"), "ADR-0120");

    internal static RegraCatalogo RegraComOrigemRepetida() => RegraCatalogo.Criar(
        CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", TipoRegra.CriterioRemanejamento,
        Json("""{"destinoFinalCodigo":"AC","ordens":[{"origem":"LB_PPI","destinos":["LB_Q"]},{"origem":"LB_PPI","destinos":["LB_Q"]}]}"""),
        Json("[]"), "ADR-0120");

    internal static void ConfigurarRegra(Mocks mocks, RegraCatalogo regra) =>
        mocks.RegraCatalogoReader.ObterAsync(CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", Arg.Any<CancellationToken>()).Returns(regra);

    internal sealed record Mocks(
        IProcessoSeletivoRepository Repository, IRegraCatalogoReader RegraCatalogoReader, IUnitOfWork UnitOfWork);

    internal static Mocks NovosMocks(ProcessoSeletivo? processo, Guid processoId)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processoId, Arg.Any<CancellationToken>()).Returns(processo);
        return new Mocks(repository, Substitute.For<IRegraCatalogoReader>(), Substitute.For<IUnitOfWork>());
    }

    internal static ProcessoSeletivo NovoProcesso() =>
        ProcessoSeletivo.Criar(
            "PS 2026", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

    /// <summary>Processo e mocks, com o catálogo devolvendo a regra de cascata válida.</summary>
    internal static (ProcessoSeletivo Processo, Mocks Mocks) ProcessoComRegraCascataNoCatalogo()
    {
        ProcessoSeletivo processo = NovoProcesso();
        Mocks mocks = NovosMocks(processo, processo.Id);
        ConfigurarRegra(mocks, RegraCascataValida());
        return (processo, mocks);
    }

    internal static ProcessoSeletivo NovoProcessoComCascata()
    {
        ProcessoSeletivo processo = NovoProcesso();
        ConfiguracaoCascataRemanejamento cascata = ConfiguracaoCascataRemanejamento.Criar(
            ReferenciaRegra.De(CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", HashFixo),
            "AC", [DestinoRemanejamento.Criar("LB_PPI", 1, "LB_Q").Value!]).Value!;
        processo.DefinirCascataRemanejamento(cascata).IsSuccess.Should().BeTrue();
        return processo;
    }

    internal static DefinirCascataRemanejamentoCommand Comando(Guid processoId, int ordem = 1) => new(
        processoId, CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", "AC", [new DestinoRemanejamentoInput("LB_PPI", ordem, "LB_Q")]);

    public static TheoryData<string?, string?, string?, IReadOnlyList<DestinoRemanejamentoInput>?> CombinacoesParciais() =>
        new()
        {
            { CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), null, null, null },
            { null, "v1", null, null },
            { null, null, "AC", null },
            { null, null, null, [new DestinoRemanejamentoInput("LB_PPI", 1, "LB_Q")] },
            { CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", null, null },
            { CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", "AC", null },
        };

    internal static FaseCronograma FaseDeResultadoFinal() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(resultado: "RESULTADO_FINAL"),
        bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;

    /// <summary>Processo publicado, que <see cref="ProcessoSeletivo.MutacaoBloqueada"/> recusa.</summary>
    internal static ProcessoSeletivo NovoProcessoPublicado()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS 2026 — Publicado", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        DefinirOAtendimento(processo);
        DefinirAsVagasDeAmpla(processo);
        DefinirAClassificacaoImportada(processo);
        DefinirOCronogramaEAEtapa(processo);
        DefinirATaxaEAsDeclaracoes(processo);
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        processo.Publicar(new CenarioDeCongelamento { Dados = DadosDoEdital(), Documento = DocumentoDoEdital() }).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static void DefinirOAtendimento(ProcessoSeletivo processo) =>
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!).IsSuccess.Should().BeTrue();

    private static void DefinirAsVagasDeAmpla(ProcessoSeletivo processo)
    {
        ReferenciaRegra regraDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia();
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        ConfiguracaoDistribuicaoVagas distribuicao = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = regraDistribuicao, Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
        processo.DefinirDistribuicaoVagas([distribuicao], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    private static void DefinirAClassificacaoImportada(ProcessoSeletivo processo)
    {
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = RegrasDoCatalogoDeTeste.ClassificacaoImportada.Referencia(),
            RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
        }).Value!;
        processo.DefinirClassificacao(classificacao).IsSuccess.Should().BeTrue();
    }

    private static void DefinirOCronogramaEAEtapa(ProcessoSeletivo processo)
    {
        FaseCronograma faseConforme = FaseDeResultadoFinal();
        ConferenciasDasBancasPorChave conferencias = new(faseConforme.BancasRequeridas.Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));
        processo.DefinirCronogramaFases([faseConforme], [], conferencias).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
    }

    private static void DefinirATaxaEAsDeclaracoes(ProcessoSeletivo processo)
    {
        // Publicar sem declarar a cobrança de taxa é recusado.
        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo, regraDeDesempate: RegrasDoCatalogoDeTeste.MaiorIdade.Referencia());
    }

    private static DadosEdital DadosDoEdital() => DadosEdital.Criar(
        "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)), new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), Guid.CreateVersion7()).Value!;

    private static DocumentoCongelado DocumentoDoEdital() => new(
        System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["status"] = "ok" }.ToJsonString()), "1.0", "canonical-json/sha256@v1", HashFixo);
}

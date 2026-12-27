namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Semeia um Processo Seletivo conforme e o publica pelo caminho real do
/// agregado (Publicar → <see cref="VersaoConfiguracao"/>), persistindo tudo numa
/// transação. É o ponto de partida dos testes que precisam de um certame já
/// publicado para exercitar o que vem DEPOIS — em especial os que atacam a tabela
/// de versões com SQL cru.
/// </summary>
internal static class ProcessoSeletivoPublicacaoSeeder
{
    private static readonly string HashDocumento = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];
    private static readonly SnapshotPublicacaoCanonicalizer Canonicalizer = new();

    /// <summary>
    /// O que a publicação produz: o certame, o id do ATO que criou a versão (decidido pela
    /// raiz; o ato em si é registrado depois, em Publicações — ADR-0108) e a versão congelada.
    /// </summary>
    internal sealed record Resultado(Guid ProcessoId, Guid AtoId, Guid VersaoId);

    internal static ReferenciaRegra Regra(string codigo)
    {
        RegraCatalogoSeedItem regra = RegraCatalogoSeed.Itens.Single(r => r.Codigo == codigo && r.Versao == "v1");
        return ReferenciaRegra.De(codigo, regra.Versao, regra.ComputarHash());
    }

    /// <summary>
    /// Processo com as quatro dimensões estruturalmente obrigatórias
    /// preenchidas (etapas, atendimento, distribuição de vagas, classificação)
    /// — o mínimo que <c>AvaliarConformidade</c> exige para publicar.
    /// </summary>
    public static ProcessoSeletivo NovoProcessoConforme(string nome, DateTimeOffset? inicioDaFase = null, FaseCronograma? fase = null)
    {
        ProcessoSeletivo processo = ProcessoVazio(nome);
        DefinirAtendimentoEspecializadoVazio(processo);
        processo.DefinirDistribuicaoVagas([DistribuicaoDaModalidadeAmpla()], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirPreenchimentoDasVagas(PreenchimentoFederalDeTeste.CriarParaAmpla()).IsSuccess.Should().BeTrue();
        DefinirClassificacaoImportadaEFaseDeResultadoFinal(processo, inicioDaFase, fase);

        DefinirTaxaEFormularioDeInscricao(processo);
        return processo;
    }

    // Publicar sem declarar cobrança de taxa é recusado (CA-01).
    private static void DefinirTaxaEFormularioDeInscricao(ProcessoSeletivo processo)
    {
        DefinirTaxaInscricaoNaoCobra(processo);
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL").Id);
    }

    private static ProcessoSeletivo ProcessoVazio(string nome)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(nome, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        return processo;
    }

    private static void DefinirAtendimentoEspecializadoVazio(ProcessoSeletivo processo) =>
        processo.DefinirAtendimentoEspecializado(
            AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.NewGuid(), "LEDOR", "Ledor")], []).Value!).IsSuccess.Should().BeTrue();

    private static ModalidadeSelecionada ModalidadeAmplaDeTeste() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    private static ConfiguracaoDistribuicaoVagas DistribuicaoDaModalidadeAmpla() => ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
        new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo()), Modalidades = [ModalidadeAmplaDeTeste()] },
        new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static void DefinirClassificacaoImportadaEFaseDeResultadoFinal(ProcessoSeletivo processo, DateTimeOffset? inicioDaFase = null, FaseCronograma? fase = null)
    {
        DefinirClassificacaoImportada(processo);
        DefinirFaseDeResultadoFinalComProvaObjetiva(processo, inicioDaFase, fase);
    }

    private static void DefinirClassificacaoImportada(ProcessoSeletivo processo)
    {
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo()),
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
        }).Value!;
        processo.DefinirClassificacao(classificacao).IsSuccess.Should().BeTrue();
    }

    private static void DefinirFaseDeResultadoFinalComProvaObjetiva(ProcessoSeletivo processo, DateTimeOffset? inicioDaFase = null, FaseCronograma? fase = null)
    {
        processo.DefinirCronogramaFases([fase ?? FaseDeResultadoFinal(inicioDaFase)], [], new([])).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = ProvaObjetivaDoResultadoFinal();
        PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    /// <param name="inicioDaFase">O início da fase, que dura trinta dias; sem ele, janeiro de 2026.</param>
    /// <param name="regraDosRecursos">A regra com que a banca de recursos delibera; sem ela, a de <see cref="BancasDeTeste.Regra()"/>.</param>
    /// <param name="regraDaHomologacao">
    /// A regra da banca de homologação quando ela própria julga o recurso: a fase fica sem banca de recursos.
    /// </param>
    internal static FaseCronograma FaseDeResultadoFinal(DateTimeOffset? inicioDaFase = null, RegraDeDeliberacao? regraDosRecursos = null, RegraDeDeliberacao? regraDaHomologacao = null) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            Ordem: 1, Inicio: inicioDaFase ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: inicioDaFase?.AddDays(30) ?? new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
            UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(formularioCodigo: HomologacaoDasInscricoesDeTeste.FormularioDoRecurso),
        bancasRequeridas: BancasDaFaseDeResultado(regraDosRecursos, regraDaHomologacao)).Value!;

    private static BancaRequerida[] BancasDaFaseDeResultado(RegraDeDeliberacao? regraDosRecursos, RegraDeDeliberacao? regraDaHomologacao)
    {
        BancaRequerida homologacao = BancasDeTeste.DaHomologacaoDasInscricoesDaFase();
        return regraDaHomologacao is null
            ? [homologacao, BancasDeTeste.DeRecursosDaFase(regraDosRecursos)]
            : [BancaRequerida.Criar(homologacao.Chave, homologacao.Tipo, [], regraDaHomologacao)];
    }

    private static EtapaProcesso ProvaObjetivaDoResultadoFinal() => EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    /// <summary>
    /// Não cobra taxa — declaração padrão dos seeders desta classe, que representam processos
    /// publicáveis e não testam a dimensão de taxa em si (CA-01).
    /// </summary>
    private static void DefinirTaxaInscricaoNaoCobra(ProcessoSeletivo processo)
    {
        Result<ConfiguracaoTaxaInscricao> taxaResult = ConfiguracaoTaxaInscricao.Criar(
            cobra: false, valor: null, fundamentosCodigos: null);
        taxaResult.IsSuccess.Should().BeTrue(taxaResult.Error?.Message);
        processo.DefinirTaxaInscricao(taxaResult.Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
        CriterioDesempate criterio = CriterioDesempate.Criar(1, Regra(RegraDeDesempate.MaiorIdade.Codigo()), new ParametrosDesempateMaiorIdade()).Value!;
        processo.DefinirCriteriosDesempate([criterio]).IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Processo com a oferta federal completa (Lei 12.711: as 8 modalidades federais +
    /// AC, referência demográfica, regra de ajuste) e, por padrão, a cascata de
    /// remanejamento que a cobre — a matriz legal completa (8×7, fallback AC), a mesma
    /// forma semeada em <c>REMANEJAMENTO_ORDEM_LEI_12711 v1</c>. É o processo mínimo que
    /// <c>PendenciaDaCascata</c> considera conforme quando a oferta usa o regime federal —
    /// as demais quatro dimensões estruturais (etapas, atendimento,
    /// classificação, cronograma) são as mesmas de <see cref="NovoProcessoConforme"/>.
    /// </summary>
    /// <param name="comCascata">
    /// <see langword="false"/> devolve o processo SEM a cascata — a oferta federal continua
    /// exigindo-a (as 8 modalidades são <c>SegueCascata</c>), então este processo não é
    /// publicável até que a cascata seja definida à parte. Usado pelos testes de
    /// concorrência que racionam <c>DefinirCascataRemanejamentoCommand</c> contra
    /// <c>PublicarProcessoSeletivoCommand</c> — o padrão <see langword="true"/> preserva o
    /// comportamento anterior para os demais chamadores.
    /// </param>
    public static ProcessoSeletivo NovoProcessoComOfertaFederalECascata(string nome, bool comCascata = true)
    {
        ProcessoSeletivo processo = ProcessoVazio(nome);
        DefinirAtendimentoEspecializadoVazio(processo);
        processo.DefinirDistribuicaoVagas([OfertaFederalCompleta()], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        DefinirClassificacaoImportadaEFaseDeResultadoFinal(processo);

        if (comCascata)
        {
            processo.DefinirCascataRemanejamento(CascataLegalCompleta()).IsSuccess.Should().BeTrue();
        }

        DefinirTaxaEFormularioDeInscricao(processo);
        PrepararPublicoFederal(processo);

        return processo;
    }

    private static void PrepararPublicoFederal(ProcessoSeletivo processo)
    {
        RegrasDeAplicabilidadeDeTeste.DerivarOQueAOpcaoPelasCotasCita(processo);
        PublicoDasEtapasDeTeste.Declarar(processo, processo.Etapas.Single(), "MODALIDADE_CONVOCACAO");
    }

    internal static ConfiguracaoDistribuicaoVagas OfertaFederalCompleta()
    {
        IReadOnlyList<ModalidadeSelecionada> modalidades = ModalidadesDaOfertaFederal();

        return ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 50,
                PercentualDaReservaLegal = 0.5m,
                RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Lei12711.Codigo()),
                RegraDeAjuste = Regra(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo()),
                ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(
                Guid.CreateVersion7(), "Censo IBGE 2022", 78.55m, 1.20m, 8.40m, "Lei 12.711/2012 art. 3º").Value!,
                Modalidades = modalidades
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static List<ModalidadeSelecionada> ModalidadesFederais()
    {
        List<ModalidadeSelecionada> modalidades = [ModalidadeAmplaFederal()];
        modalidades.AddRange(ModalidadesFederaisLei12711.Codigos.Select(ModalidadeFederal));
        return modalidades;
    }

    private static ModalidadeSelecionada ModalidadeAmplaFederal() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Lei 12.711/2012 art. 1º" }).Value!;

    private static ModalidadeSelecionada ModalidadeFederal(string codigo) => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.DentroDaReservaLegal) with { Descricao = $"Reserva {codigo}", RegraRemanejamento = RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento, AcaoQuandoIndeferido = "RETIRA_A_MODALIDADE", BaseLegal = "Lei 12.711/2012, alterada pela Lei 14.723/2023" }).Value!;

    /// <summary>A matriz legal completa (8×7), fallback AC — mesma forma semeada em REMANEJAMENTO_ORDEM_LEI_12711 v1.</summary>
    internal static ConfiguracaoCascataRemanejamento CascataLegalCompleta(char semente = 'f')
    {
        IReadOnlyList<string> origens = ModalidadesFederaisLei12711.Codigos;
        List<DestinoRemanejamento> destinos = [];
        foreach (string origem in origens)
        {
            string[] destinosDaOrigem = [.. origens.Where(o => o != origem)];
            for (int i = 0; i < destinosDaOrigem.Length; i++)
            {
                destinos.Add(DestinoRemanejamento.Criar(origem, i + 1, destinosDaOrigem[i]).Value!);
            }
        }

        return ConfiguracaoCascataRemanejamento.Criar(
            ReferenciaRegra.De(CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", new string(semente, 64)), ModalidadesFederaisLei12711.Ac, destinos).Value!;
    }

    /// <summary>
    /// Publica o processo pelo agregado e persiste raiz, documento e versão 1
    /// da configuração — o mesmo caminho do handler, sem a pipeline HTTP.
    /// </summary>
    public static Task<Resultado> PublicarAsync(ProcessoSeletivoDbFixture fixture, string nome, DateTimeOffset? inicioDaFase = null) =>
        PublicarAsync(fixture, NovoProcessoConforme(nome, inicioDaFase));

    internal static async Task<Resultado> PublicarAsync(ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        return await PublicarAsync(fixture.CreateDbContext, processo);
    }

    internal static async Task<Resultado> PublicarAsync(Func<UniPlusDbContext> criarContexto, ProcessoSeletivo processo)
    {
        PreenchimentoFederalDeTeste.DeclararParaOfertaInstitucionalAmpla(processo);
        DocumentoAPublicar documento = DocumentoDoEditalConfirmado(processo);
        VersaoConfiguracao versao = PublicarProcesso(processo, documento);

        await PersistirAsync(criarContexto, processo, documento, versao);

        return new Resultado(processo.Id, versao.AtoCriadorId, versao.Id);
    }

    private static DocumentoAPublicar DocumentoDoEditalConfirmado(ProcessoSeletivo processo)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processo.Id, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, HashDocumento, TimeProvider.System).IsSuccess.Should().BeTrue();

        return documento;
    }

    private static VersaoConfiguracao PublicarProcesso(ProcessoSeletivo processo, DocumentoAPublicar documento)
    {
        DadosEdital dados = DadosDoEdital(documento);
        SnapshotCanonico canonico = Canonicalizer.Canonicalizar(new EntradaCanonicalizacao(
            processo, dados, documento.HashSha256!, FusoInstitucional.ZoneId,
            Retificacao: null, Conformidade: null, DadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(CalendarioDiasUteis: ExemploDeProcessoSeletivoDadosDoEdital.CalendarioRico(), ValoresSelecionaveisCongelados: CatalogoDoConjuntoBasico.ComValoresCongelados(), TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo),
            DadosDerivadosCongelados: DadosDerivadosCongeladosDeTeste.Padrao)));

        Result<VersaoConfiguracao> publicarResult = processo.Publicar(
            new CenarioDeCongelamento { Dados = dados, Documento = new DocumentoCongelado(canonico.Bytes, canonico.SchemaVersion, canonico.AlgoritmoHash, documento.HashSha256!), AtorUsuarioContaId = "integration-test-user", Contagem = ContagemDePrazosDeTeste.ComCalendarioVigente });
        publicarResult.IsSuccess.Should().BeTrue(publicarResult.Error?.Message);

        return publicarResult.Value!;
    }

    private static DadosEdital DadosDoEdital(DocumentoAPublicar documento) => DadosEdital.Criar(
        numero: "001/2026",
        periodoInscricaoInicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        periodoInscricaoFim: new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
        documentoEditalId: documento.Id).Value!;

    private static async Task PersistirAsync(
        Func<UniPlusDbContext> criarContexto, ProcessoSeletivo processo, DocumentoAPublicar documento, VersaoConfiguracao versao)
    {
        await using UniPlusDbContext context = criarContexto();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(context);
        await repository.AdicionarAsync(processo, CancellationToken.None);
        await context.DocumentosAPublicar.AddAsync(documento, CancellationToken.None);
        await repository.AdicionarVersaoConfiguracaoAsync(versao, CancellationToken.None);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    private static ModalidadeSelecionada AmplaDaOfertaFederal() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Lei 12.711/2012 art. 1º" }).Value!;


    private static ModalidadeSelecionada CotaDaOfertaFederal(string codigo) => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.DentroDaReservaLegal) with { Descricao = $"Reserva {codigo}", RegraRemanejamento = RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento, AcaoQuandoIndeferido = "RETIRA_A_MODALIDADE", BaseLegal = "Lei 12.711/2012, alterada pela Lei 14.723/2023" }).Value!;


    internal static IReadOnlyList<ModalidadeSelecionada> ModalidadesDaOfertaFederal() =>
    [
        AmplaDaOfertaFederal(),
        .. ModalidadesFederaisLei12711.Codigos.Select(CotaDaOfertaFederal),
    ];

}

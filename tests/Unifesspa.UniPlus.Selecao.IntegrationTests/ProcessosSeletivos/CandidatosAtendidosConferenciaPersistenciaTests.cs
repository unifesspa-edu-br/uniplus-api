namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Chaves;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A coincidência entre a conferência de publicação e o item de conformidade dos candidatos atendidos
/// pelas bancas requeridas. <c>FaseCronograma.Criar</c> recusa a banca sem candidatos atendidos ao lado de
/// banca do mesmo tipo com candidatos atendidos, mas esse estado é <b>materializável</b>: o EF hidrata
/// <c>bancas_requeridas</c> e <c>categorias_julgadas</c> direto das linhas, sem passar pela
/// fábrica, e nada no banco obriga uma banca a ter candidatos atendidos quando outra do mesmo tipo os tem.
/// </summary>
/// <remarks>
/// <para>
/// Sem as duas metades, um certame carregado do banco nesse estado seria publicado sem dizer
/// quem responde por qual matéria, e o defeito só apareceria no primeiro parecer ou no
/// primeiro recurso — longe da causa, e sem o operador ter visto pendência no checklist.
/// </para>
/// <para>
/// A prova precisa de Postgres real e de SQL cru: nenhum caminho do domínio produz o estado
/// que se está defendendo.
/// </para>
/// </remarks>
public sealed class CandidatosAtendidosConferenciaPersistenciaTests : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly string HashFixo = string.Concat(Enumerable.Repeat("a712345678", 7))[..64];

    /// <summary>
    /// O tipo de banca é o MESMO nas duas bancas da fase semeada: os candidatos atendidos dizem se elas
    /// julgam em paralelo ou se uma atende todos os candidatos ao lado da outra.
    /// </summary>
    private static readonly Guid TipoBancaOrigemId = Guid.CreateVersion7();

    private readonly ProcessoSeletivoDbFixture _fixture;

    public CandidatosAtendidosConferenciaPersistenciaTests(ProcessoSeletivoDbFixture fixture) =>
        _fixture = fixture;

    [Fact(DisplayName = "Banca hidratada sem candidatos atendidos, ao lado de outra do mesmo tipo, marca o item pendente e recusa a publicação")]
    public async Task BancaSemCandidatosAtendidos_ItemPendenteEPublicacaoRecusada()
    {
        Guid processoId = await SemearProcessoConformeAsync($"PS 1428 sem candidatos atendidos {Guid.CreateVersion7()}");
        await ApagarCandidatosAtendidosDeAsync(processoId, "ETNICO_RACIAL");
        await using UniPlusDbContext db = _fixture.CreateDbContext();
        ProcessoSeletivo processo = await CarregarAsync(db, processoId);
        AfirmarQueABancaHidratouSemCandidatosAtendidos(processo);
        AfirmarOItemPendenteDosCandidatosAtendidos(processo);

        Result<VersaoConfiguracao> publicacao = Publicar(processo);

        publicacao.IsFailure.Should().BeTrue(
            "linha legada não pode congelar um edital em que uma banca atende todos os candidatos e outra do mesmo tipo só alguns");
        publicacao.Error!.Code.Should().Be("BancaRequerida.CandidatosAtendidosObrigatorios");
    }

    private static void AfirmarQueABancaHidratouSemCandidatosAtendidos(ProcessoSeletivo processo) =>
        processo.CronogramaFases.Single().BancasRequeridas
            .Should().Contain(b => b.CandidatosAtendidos.Count == 0,
                "pré-condição: o EF hidratou a banca sem candidatos atendidos sem passar por fábrica nenhuma");

    private static void AfirmarOItemPendenteDosCandidatosAtendidos(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(ComCalendario()))
            .Should().ContainSingle(i => i.Codigo == "cronograma_candidatos_atendidos_das_bancas")
            .Which.Ok.Should().BeFalse(
                "quem monta o edital precisa ver a pendência; invariante que só existe no domínio não aparece no checklist");

    [Fact(DisplayName = "Duas bancas do mesmo tipo hidratadas com os MESMOS candidatos atendidos julgam em paralelo: item conforme e publica")]
    public async Task CandidatosAtendidosIguais_BancasParalelas_ItemConformeEPublica()
    {
        Guid processoId = await SemearProcessoConformeAsync($"PS 1428 candidatos atendidos iguais {Guid.CreateVersion7()}");
        await UniformizarCandidatosAtendidosAsync(processoId);
        await using UniPlusDbContext db = _fixture.CreateDbContext();
        ProcessoSeletivo processo = await CarregarAsync(db, processoId);
        ConferirQueAsBancasDocumentaisSeguemComCandidatosAtendidos(processo);

        ItemDosCandidatosAtendidosDasBancas(processo).Ok.Should().BeTrue();
        Outbox.Cascading.PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        Result<VersaoConfiguracao> publicacao = Publicar(processo);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
    }

    [Fact(DisplayName = "Contraprova: a mesma configuração com candidatos atendidos distintos tem o item conforme e publica")]
    public async Task CandidatosAtendidosDistintos_ItemConformeEPublica()
    {
        Guid processoId = await SemearProcessoConformeAsync($"PS 1428 candidatos atendidos ok {Guid.CreateVersion7()}");

        await using UniPlusDbContext db = _fixture.CreateDbContext();
        ProcessoSeletivo processo = await CarregarAsync(db, processoId);

        ItemDosCandidatosAtendidosDasBancas(processo).Ok.Should().BeTrue();

        Outbox.Cascading.PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        Result<VersaoConfiguracao> publicacao = Publicar(processo);

        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
    }

    /// <summary>Apaga os candidatos atendidos da banca que julga <paramref name="codigo"/>, deixando-a sem nenhum.</summary>
    private Task ApagarCandidatosAtendidosDeAsync(Guid processoId, string codigo) => ExecutarAsync(
        """
        DELETE FROM selecao.categorias_julgadas c
         USING selecao.bancas_requeridas b, selecao.fases_cronograma f
         WHERE c.banca_requerida_id = b.id
           AND b.fase_cronograma_id = f.id
           AND c.codigo = @codigo
           AND f.processo_seletivo_id = @processo
        """,
        comando =>
        {
            comando.Parameters.AddWithValue("codigo", codigo);
            comando.Parameters.AddWithValue("processo", processoId);
        },
        linhasEsperadas: 1);

    /// <summary>
    /// Faz as duas bancas do mesmo tipo julgarem a MESMA categoria: as duas formam um grupo de bancas em paralelo.
    /// </summary>
    private Task UniformizarCandidatosAtendidosAsync(Guid processoId) => ExecutarAsync(
        """
        UPDATE selecao.categorias_julgadas c
           SET codigo = 'RENDA'
          FROM selecao.bancas_requeridas b, selecao.fases_cronograma f
         WHERE c.banca_requerida_id = b.id
           AND b.fase_cronograma_id = f.id
           AND c.codigo = 'ETNICO_RACIAL'
           AND f.processo_seletivo_id = @processo
        """,
        comando => comando.Parameters.AddWithValue("processo", processoId),
        linhasEsperadas: 1);

    private static ItemConformidade ItemDosCandidatosAtendidosDasBancas(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Com(ComCalendario()))
            .Should().ContainSingle(i => i.Codigo == "cronograma_candidatos_atendidos_das_bancas").Which;

    private static void ConferirQueAsBancasDocumentaisSeguemComCandidatosAtendidos(ProcessoSeletivo processo) =>
        processo.CronogramaFases.Single().BancasRequeridas.Where(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental)
            .Should().OnlyContain(b => b.CandidatosAtendidos.Count == 1,
                "pré-condição: as duas bancas seguem com candidatos atendidos declarados — o que mudou foi serem os mesmos");

    /// <summary>
    /// Calendário vigente mínimo — o prazo de interposição corre em dia útil, e sem ele a
    /// publicação recusaria por uma pendência que não é a testada aqui.
    /// </summary>
    private static ContextoDeContagemDePrazos ComCalendario() => new(
        CalendarioDiasUteisCongelado.Criar(
            Guid.CreateVersion7(),
            "2026",
            CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Value!,
            [DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, 1), "NACIONAL", null, null, null).Value!]).Value,
        FusoInstitucional: TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));

    private static Result<VersaoConfiguracao> Publicar(ProcessoSeletivo processo) => processo.Publicar(new CenarioDeCongelamento
    {
        Dados = DadosEdital.Criar(
            "001/2026",
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
            new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
            Guid.CreateVersion7()).Value!,
        Documento = new DocumentoCongelado("{}"u8.ToArray(), "1.1", "canonical-json/sha256@v1", HashFixo),
        AtorUsuarioContaId = "teste",
        Contagem = ComCalendario(),
        MotivosEscolhidos = new MotivosEscolhidos(MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo), numeroDaVersaoQueNasce: 1),
    });

    /// <summary>
    /// Processo estruturalmente publicável cuja única fase publica o preliminar e o definitivo
    /// da matéria e admite recurso ancorado no preliminar — o único jeito de chegar à linha,
    /// porque a fábrica recusa gravar a âncora incoerente.
    /// </summary>
    private async Task<Guid> SemearProcessoConformeAsync(string nome)
    {
        await using UniPlusDbContext db = _fixture.CreateDbContext();
        ProcessoSeletivo processo = ProcessoComCronogramaEEtapa(nome);
        DefinirAsVagas(processo);
        DefinirAClassificacao(processo);
        DefinirAsDeclaracoesObrigatorias(processo);
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single().Id);
        processo.DefinirAtendimentoEspecializado(RecursoDeAtendimentoDeTeste.Criar(db)).IsSuccess.Should().BeTrue();
        await db.ProcessosSeletivos.AddAsync(processo);
        await db.SaveChangesAsync();

        return processo.Id;
    }

    private static ProcessoSeletivo ProcessoSiSuSemConfiguracao(string nome) => ProcessoSeletivo.Criar(
        nome, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

    private static ProcessoSeletivo ProcessoComCronogramaEEtapa(string nome)
    {
        ProcessoSeletivo processo = ProcessoSiSuSemConfiguracao(nome);

        processo.DefinirCronogramaFases([FaseConforme()], [], new([]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([
            EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "RESULTADO_FINAL"),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!,
        ], new([])).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static void DefinirAsVagas(ProcessoSeletivo processo)
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        processo.DefinirDistribuicaoVagas(
            [ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
                new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), 'a'), Modalidades = [modalidade] },
                new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    private static void DefinirAClassificacao(ProcessoSeletivo processo)
    {
        processo.DefinirClassificacao(
            ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
            {
                RegraCalculo = Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), 'b'),
                RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            }).Value!).IsSuccess.Should().BeTrue();
    }

    private static void DefinirAsDeclaracoesObrigatorias(ProcessoSeletivo processo)
    {
        processo.DefinirAlgoritmoContagemPrazo(
            Regra(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo(), 'd'))
            .IsSuccess.Should().BeTrue();

        processo.DefinirTaxaInscricao(
            ConfiguracaoTaxaInscricao.Criar(cobra: false, valor: null, fundamentosCodigos: null).Value!).IsSuccess.Should().BeTrue();
        DeclaracoesObrigatoriasDeTeste.Declarar(processo);
        foreach (EtapaProcesso etapa in processo.Etapas)
            PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    private async Task ExecutarAsync(string sql, Action<NpgsqlCommand> parametrizar, int linhasEsperadas)
    {
        await using NpgsqlConnection conexao = new(_fixture.ConnectionString);
        await conexao.OpenAsync();

        await using NpgsqlCommand comando = new(sql, conexao);
        parametrizar(comando);

        int afetadas = await comando.ExecuteNonQueryAsync();
        afetadas.Should().Be(linhasEsperadas, "a adulteração precisa alcançar exatamente as linhas que o cenário descreve");
    }

    private static async Task<ProcessoSeletivo> CarregarAsync(UniPlusDbContext db, Guid processoId) =>
        await ComCronogramaEConfiguracoes(ComBancasEFormularios(db.ProcessosSeletivos))
            .AsSplitQuery()
            .FirstAsync(p => p.Id == processoId);

    private static IQueryable<ProcessoSeletivo> ComBancasEFormularios(IQueryable<ProcessoSeletivo> consulta) =>
        consulta
            .Include(p => p.IdentidadesDasBancas).ThenInclude(b => b.ModalidadesDaConvocacao)
            .Include(p => p.IdentidadesDasBancas).ThenInclude(b => b.ItensDeConferencia)
            .Include(p => p.Etapas)
            .Include(p => p.DistribuicaoVagas).ThenInclude(d => d.Modalidades)
            .Include(p => p.Classificacao)
            .Include(p => p.Formularios).ThenInclude(f => f.Paginas)
            .Include(p => p.Campos).ThenInclude(f => f.Precondicoes)
            .Include(p => p.AtendimentoEspecializado).ThenInclude(a => a!.Recursos);

    private static IQueryable<ProcessoSeletivo> ComCronogramaEConfiguracoes(IQueryable<ProcessoSeletivo> consulta) =>
        consulta
            .Include(p => p.CronogramaFases).ThenInclude(f => f.Produtos)
            .Include(p => p.CronogramaFases).ThenInclude(f => f.RegraRecurso)
            .Include(p => p.CronogramaFases).ThenInclude(f => f.BancasRequeridas).ThenInclude(b => b.CandidatosAtendidos)
            .Include(p => p.ConfiguracaoTaxaInscricao)
            .Include(p => p.CriteriosDesempate);

    private static ReferenciaRegra Regra(string codigo, char semente) =>
        ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    private static FaseCronograma FaseConforme()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

        return FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origemId: Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true,
                coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(
                Ordem: 1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(
                [preliminar, ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)], RegraDeRecurso(preliminar.Id)) with
            { TiposDeDecisao = [TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(), TipoMotivoDeDecisao.AnaliseDocumental.Codigo()] },
            bancasRequeridas: [.. BancasDoMesmoTipoComCandidatosAtendidosDistintos(), BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DeRecursosDaFase()]).Value!;
    }

    private static BancaRequerida[] BancasDoMesmoTipoComCandidatosAtendidosDistintos() =>
    [
        BancaDosCandidatosAtendidos("RENDA"),
        BancaDosCandidatosAtendidos("ETNICO_RACIAL"),
    ];

    private static BancaRequerida BancaDosCandidatosAtendidos(string categoriaCodigo) =>
        BancaRequerida.Criar(FormacaoDeChaveLocal.Formar("banca", categoriaCodigo, new ChavesEmUso()),
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental, TipoBancaOrigemId),
            [CategoriaJulgada.Criar(Guid.CreateVersion7(), categoriaCodigo, categoriaCodigo)],
            BancasDeTeste.Regra());

    private static RegraRecursoFase RegraDeRecurso(Guid produtoPreliminarId) =>
        RegraRecursoFase.Criar(
            Regra(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), 'e'),
            ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormularioCodigo = "RECURSO_RESULTADO" },
            produtoPreliminarId,
            ProcedimentosDeRecurso.De([.. HomologacaoDasInscricoesDeTeste.ProcedimentosDaHomologacao().Itens,
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, Regra(RegraDeProcedimentoDoRecurso.Conferencia.Codigo(), '8'))])).Value!;
}

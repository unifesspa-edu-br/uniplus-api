namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Results;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Monta e persiste um <see cref="ProcessoSeletivo"/> minimamente conforme
/// (CA-07: etapas, atendimento especializado, distribuição de vagas,
/// classificação) mais um <see cref="DocumentoAPublicar"/> já confirmado — o
/// par exigido por <c>PublicarProcessoSeletivoCommand</c> para publicar com
/// sucesso. Reusado pelos cenários de cascading (V8/V9) e pelos testes de
/// endpoint HTTP — todos exercitam a publicação real, não um agregado de
/// brinquedo (diferente do precedente <c>Edital</c>, cujo <c>Criar/Publicar</c>
/// trivial não existe mais no modelo atual).
/// </summary>
internal static partial class ProcessoSeletivoPublicavelSeeder
{
    // 64 caracteres hex minúsculos — shape de SHA-256 exigido por
    // HashCanonicalComputer.IsValidHashShape; valor arbitrário (não é
    // recomputado, só precisa satisfazer o formato).
    private static readonly string HashFixo = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];

    // O que a fase única declara decidir: os motivos escolhidos nela nos testes são deste tipo, e o motivo só vale no lugar que
    // declara o tipo dele.
    private static readonly string[] TiposDeDecisaoDaFaseUnica = [TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo()];

    /// <summary>A fase que coleta a inscrição, agrupa as etapas e publica o resultado que homologa as inscrições.</summary>
    internal static FaseCronograma FaseDeResultadoFinal(OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra>? regras = null) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase_resultado_final").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: opcoes.OrigemDaFaseDeResultado ?? Guid.CreateVersion7(), codigo: "RESULTADO_FINAL", origemData: OrigemDataFase.NoEdital, agrupaEtapas: !opcoes.SemEtapas && !opcoes.ConfirmaORetornoDoInep, permitePedidoDeReenvio: false, coletaInscricao: !opcoes.ConfirmaORetornoDoInep && (opcoes.ComInscricaoNaFaseDeResultado || (opcoes.Origem == OrigemCandidatos.InscricaoPropria && !opcoes.ComDadosDaInscricao)),
            coletaSolicitacaoIsencao: opcoes.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(
            Ordem: opcoes.ConfirmaORetornoDoInep ? 3 : opcoes.OrdemDaFaseDeResultado, Inicio: opcoes.ConfirmaORetornoDoInep && !opcoes.ImportacaoDoInepJaEncerrada ? new DateTimeOffset(2101, 1, 1, 0, 0, 0, TimeSpan.Zero) : opcoes.InicioDaFaseDeResultado ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: opcoes.ConfirmaORetornoDoInep && !opcoes.ImportacaoDoInepJaEncerrada ? new DateTimeOffset(2101, 1, 31, 0, 0, 0, TimeSpan.Zero) : opcoes.FimDasInscricoes ?? new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: opcoes.UnidadeResponsavel ?? UnidadesDeTeste.Ceps),
        PublicacoesDaFaseDeResultado(opcoes, regras),
        bancasRequeridas: BancasDaFaseDeResultado(opcoes)).Value!;

    private static FaseCronograma[] FasesDoCronograma(OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra> regras)
    {
        FaseCronograma[] fases = [FaseDeResultadoFinal(opcoes, regras), .. FasesDoInep(opcoes), .. opcoes.FasesAdicionais];

        return [.. fases, .. FaseDeInscricaoDoProcesso(opcoes, fases)];
    }

    private static IEnumerable<FaseCronograma> FasesDoInep(OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        if (!opcoes.ConfirmaORetornoDoInep)
            yield break;
        if (opcoes.Origem == OrigemCandidatos.InscricaoPropria)
            yield return FormularioDeTeste.FaseDeInscricao(1, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                opcoes.FimDasInscricoes ?? new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), comPublicacao: false);
        yield return FaseDeImportacaoDoInep(opcoes.ImportacaoDoInepJaEncerrada);
    }

    internal static FaseCronograma FaseDeImportacaoDoInep(bool encerrada = false) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_importacao_inep").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "IMPORTACAO_NOTAS_INEP", OrigemDataFase.NoEdital,
            agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(encerrada ? 2025 : 2100, 12, 31, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), [BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDasNotasDoInep)]).Value!;

    /// <summary>
    /// A fase de código INSCRICAO, que o catálogo dá como o ponto em que os dados da inscrição ficam conhecidos: só o processo cujo
    /// teste pede os dados da inscrição a tem, no fim do cronograma; os demais não têm esses dados nem a fase.
    /// </summary>
    private static IEnumerable<FaseCronograma> FaseDeInscricaoDoProcesso(OpcoesDoProcessoSeletivoPublicavel opcoes, FaseCronograma[] fases)
    {
        if (!opcoes.ComDadosDaInscricao || opcoes.ComInscricaoNaFaseDeResultado || fases.Any(static fase => fase.ColetaInscricao))
        {
            yield break;
        }

        yield return FormularioDeTeste.FaseDeInscricao(fases.Max(static fase => fase.Ordem) + 1, comPublicacao: false);
    }

    private static PublicacoesDaFase PublicacoesDaFaseDeResultado(
        OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra>? regras) =>
        opcoes.ComCicloDeRecurso
            ? HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(
                prazoDoCatalogo: regras?[RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()],
                procedimentoDoCatalogo: regras?[RegraDeProcedimentoDoRecurso.Recorrecao.Codigo()],
                formularioCodigo: "RECURSO_RESULTADO",
                comConfirmacaoDoInep: opcoes.ConfirmaORetornoDoInep)
            : new PublicacoesDaFase(
            Produtos: opcoes.ProdutosDaFase ?? [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)],
            RegraRecurso: opcoes.RegraDeRecursoDaFase,
            TiposDeDecisao: TiposDeDecisaoDaFaseUnica,
            RegraDeHomologacao: RegraDeHomologacaoDaFaseUnica(opcoes));

    // A confirmação do INEP só vale em processo com etapa de nota do ENEM; nos demais a regra homologa toda inscrição enviada.
    private static RegraDeHomologacaoDasInscricoes RegraDeHomologacaoDaFaseUnica(OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        string resultado = opcoes.ProdutosDaFase is { Count: > 0 } ? opcoes.ProdutosDaFase[0].AtoCodigo : HomologacaoDasInscricoesDeTeste.ResultadoDaFase;

        return opcoes.ConfirmaORetornoDoInep
            ? HomologacaoDasInscricoesDeTeste.Regra(resultado, opcoes.EdicaoDoExameDaRegraDeHomologacao)
            : HomologacaoDasInscricoesDeTeste.RegraSemCondicao(resultado);
    }

    // O período de recurso conta em dias úteis: quem o declara precisa do calendário de dias úteis vigente no cadastro.
    private static async Task GarantirCalendarioVigenteDoRecursoAsync(UniPlusDbContext db, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        if (!opcoes.ComCicloDeRecurso || await db.Set<CalendarioDiasUteis>().AnyAsync(static calendario => calendario.Vigente))
        {
            return;
        }

        CalendarioDiasUteis calendario = CalendarioDiasUteis.Criar(
            "Calendário do período de recurso de teste",
            new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31),
            [new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2027, 1, 1), "Confraternização Universal")]).ValorEsperado();
        calendario.MarcarVigente().IsSuccess.Should().BeTrue();
        db.Add(calendario);
        await db.SaveChangesAsync();
    }

    // O período de recurso conta em dias úteis: o processo que o declara também declara a convenção de contagem que usa.
    private static void DeclararAConvencaoDeContagemDoRecurso(
        ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra> regras)
    {
        if (opcoes.ComCicloDeRecurso)
        {
            processo.DefinirAlgoritmoContagemPrazo(regras[ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo()]).IsSuccess.Should().BeTrue();
        }
    }

    private static List<BancaRequerida> BancasDaFaseDeResultado(OpcoesDoProcessoSeletivoPublicavel opcoes) =>
    [
        BancasDeTeste.DaHomologacaoDasInscricoesDaFase(),
        .. opcoes.ComBancaDeImportacaoDasNotas && !opcoes.ConfirmaORetornoDoInep ? [BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDasNotasDoInep)] : Array.Empty<BancaRequerida>(),
        .. opcoes.ComBancaDeImportacaoDeCandidatos ? [BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDeCandidatos)] : Array.Empty<BancaRequerida>(),
        .. opcoes.ComCicloDeRecurso ? [BancasDeTeste.DeRecursosDaFase()] : Array.Empty<BancaRequerida>(),
    ];

    public static async Task<(ProcessoSeletivo Processo, DocumentoAPublicar Documento)> SemearAsync(
        UniPlusDbContext db, OpcoesDoProcessoSeletivoPublicavel opcoes, TimeProvider? relogio = null)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(opcoes);
        ValidarNome(opcoes.Nome);
        await GarantirCalendarioVigenteDoRecursoAsync(db, opcoes);
        ProcessoSeletivo processo = CriarProcesso(db, opcoes);
        await ConfigurarAsync(db, processo, opcoes);
        DocumentoAPublicar documento = CriarDocumentoConfirmado(processo, relogio ?? TimeProvider.System);
        await PersistirProcessoEDocumentoAsync(db, processo, documento);
        return (processo, documento);
    }

    private static async Task ConfigurarAsync(UniPlusDbContext db, ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        DefinirAtendimentoEspecializado(db, processo);
        Dictionary<string, ReferenciaRegra> regras = await RegrasAsync(db);
        DefinirDistribuicaoEClassificacao(processo, opcoes, regras);
        DefinirCronogramaEDeclaracoes(processo, opcoes, regras);
        if (opcoes.ClassificacaoPeloEnem)
        {
            DefinirEtapaDoEnem(processo);
        }
        foreach (EtapaProcesso etapa in processo.Etapas.Where(static etapa => etapa.CondicaoDoPublico is null))
            PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
        DeclararAConvencaoDeContagemDoRecurso(processo, opcoes, regras);
        opcoes.Complementar?.Invoke(processo);
        PreenchimentoFederalDeTeste.DeclararParaOfertaInstitucionalAmpla(processo);
    }

    private static void DefinirDistribuicaoEClassificacao(
        ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra> regras)
    {
        if (opcoes.ClassificacaoPeloEnem)
        {
            ConfigurarClassificacaoPeloEnem(processo, regras);
            return;
        }

        DefinirDistribuicaoDeVagas(processo, regras);
        DefinirClassificacao(processo, regras);
    }

    private static void DefinirCronogramaEDeclaracoes(
        ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra> regras)
    {
        DefinirCronograma(processo, opcoes, regras);
        DefinirTaxaEDeclaracoes(processo, opcoes);
        DefinirDesempate(processo, regras);
    }

    private static Task<Dictionary<string, ReferenciaRegra>> RegrasAsync(UniPlusDbContext db) =>
        db.RolDeRegras.Where(r => r.Versao == "v1").ToDictionaryAsync(r => r.Codigo, r => r.Referencia());

    private static void DefinirDesempate(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras)
    {
        CriterioDesempate criterio = CriterioDesempate.Criar(1, regras[RegraDeDesempate.MaiorIdade.Codigo()], new ParametrosDesempateMaiorIdade()).Value!;
        processo.DefinirCriteriosDesempate([criterio]).IsSuccess.Should().BeTrue();
    }

    private static async Task PersistirProcessoEDocumentoAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, DocumentoAPublicar documento)
    {
        await db.ProcessosSeletivos.AddAsync(processo);
        await MotivosDaHomologacaoSemeados.EscolherAsync(db, processo);
        await db.DocumentosAPublicar.AddAsync(documento);
        await db.SaveChangesAsync();
        processo.DequeueDomainEvents();
    }

    private static void ValidarNome(string nome) => ArgumentException.ThrowIfNullOrWhiteSpace(nome);

    private static ProcessoSeletivo CriarProcesso(UniPlusDbContext db, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(opcoes.Nome, opcoes.Tipo ?? TiposDeProcessoDeTeste.Sisu, opcoes.Origem, opcoes.UnidadeAdministradoraOrigemId ?? Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

        if (opcoes.ProcessoSeletivoId.HasValue)
        {
            db.Entry(processo).Property(p => p.Id).CurrentValue = opcoes.ProcessoSeletivoId.Value;
        }

        return processo;
    }

    private static void DefinirAtendimentoEspecializado(UniPlusDbContext db, ProcessoSeletivo processo)
    {
        Result atendimentoResult = processo.DefinirAtendimentoEspecializado(
            RecursoDeAtendimentoDeTeste.Criar(db));
        atendimentoResult.IsSuccess.Should().BeTrue(atendimentoResult.Error?.Message);
    }

    private static void DefinirDistribuicaoDeVagas(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras)
    {
        ReferenciaRegra regraDistribuicao = regras[RegraDeDistribuicaoDeVagas.Institucional.Codigo()];
        ModalidadeSelecionada modalidade = CriarModalidadeDeAmplaConcorrencia();
        Result<ConfiguracaoDistribuicaoVagas> distribuicaoResult = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = regraDistribuicao, Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina });
        distribuicaoResult.IsSuccess.Should().BeTrue(distribuicaoResult.Error?.Message);
        Result distribuicaoDefinirResult = processo.DefinirDistribuicaoVagas([distribuicaoResult.Value!], DadosDeModalidadeDeTeste.DoCatalogo);
        distribuicaoDefinirResult.IsSuccess.Should().BeTrue(distribuicaoDefinirResult.Error?.Message);
    }

    private static ModalidadeSelecionada CriarModalidadeDeAmplaConcorrencia() =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    private static void DefinirClassificacao(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras)
    {
        ReferenciaRegra regraCalculo = regras[RegraDeCalculoDaNota.ClassificacaoImportada.Codigo()];
        ReferenciaRegra regraOrdemAlocacao = regras[RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()];
        Result<ConfiguracaoClassificacao> classificacaoResult = ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = regraCalculo,
            RegraOrdemAlocacao = regraOrdemAlocacao,
        });
        classificacaoResult.IsSuccess.Should().BeTrue(classificacaoResult.Error?.Message);
        Result classificacaoDefinirResult = processo.DefinirClassificacao(classificacaoResult.Value!);
        classificacaoDefinirResult.IsSuccess.Should().BeTrue(classificacaoDefinirResult.Error?.Message);
    }

    private static void DefinirCronograma(ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes, Dictionary<string, ReferenciaRegra> regras)
    {
        Result cronogramaResult = processo.DefinirCronogramaFases(FasesDoCronograma(opcoes, regras), [], new([]));
        if (!opcoes.SemEtapas)
        {
            DefinirEtapas(processo, opcoes);
        }
        cronogramaResult.IsSuccess.Should().BeTrue(cronogramaResult.Error?.Message);
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo, !opcoes.SemDadosBasicosNoFormularioDeInscricao);
        if (opcoes.ComCicloDeRecurso)
        {
            FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL").Id);
        }
    }

    private static void DefinirEtapas(ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        Result etapasResult = processo.DefinirEtapas([
            EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa_prova_objetiva").Value!,
                new IdentificacaoDaEtapa(Nome: "Prova Objetiva", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: opcoes.ConfirmaORetornoDoInep ? "IMPORTACAO_NOTAS_INEP" : "RESULTADO_FINAL"),
                new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!,
            .. opcoes.EtapasAdicionais,
        ], new([]));
        etapasResult.IsSuccess.Should().BeTrue(etapasResult.Error?.Message);
    }

    private static void DefinirTaxaEDeclaracoes(ProcessoSeletivo processo, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        Result<ConfiguracaoTaxaInscricao> taxaResult = ConfiguracaoTaxaInscricao.Criar(
            cobra: false, valor: null, fundamentosCodigos: null);
        taxaResult.IsSuccess.Should().BeTrue(taxaResult.Error?.Message);
        Result taxaDefinirResult = processo.DefinirTaxaInscricao(taxaResult.Value!);
        taxaDefinirResult.IsSuccess.Should().BeTrue(taxaDefinirResult.Error?.Message);
        DeclaracoesObrigatoriasDeTeste.Declarar(processo, fada: opcoes.DeclaraOFada);
    }

    private static DocumentoAPublicar CriarDocumentoConfirmado(ProcessoSeletivo processo, TimeProvider relogio)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo.Id, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        Result confirmarResult = new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, HashFixo, relogio);
        confirmarResult.IsSuccess.Should().BeTrue(confirmarResult.Error?.Message);
        return documento;
    }
}

internal sealed record OpcoesDoProcessoSeletivoPublicavel
{
    public required string Nome { get; init; }
    public bool ClassificacaoPeloEnem { get; init; }

    /// <summary>A regra de homologação confirma o retorno do INEP, que só vale em processo com etapa de nota do ENEM: vale para quem classifica pelo ENEM ou, com isto, para quem declara a etapa do ENEM por conta própria.</summary>
    public bool ComConfirmacaoDoInep { get; init; }
    public bool ImportacaoDoInepJaEncerrada { get; init; }

    internal bool ConfirmaORetornoDoInep => ClassificacaoPeloEnem || ComConfirmacaoDoInep;

    /// <summary>A edição do exame do INEP cujo retorno a regra de homologação da fase confirma; é nela que a banca que consulta o INEP atua.</summary>
    public int EdicaoDoExameDaRegraDeHomologacao { get; init; } = 2026;
    public bool ColetaSolicitacaoIsencao { get; init; }

    /// <summary>Acrescenta à fase de resultado a banca separada de importação das notas do INEP, que o processo com nota do ENEM aceita, mas não exige.</summary>
    public bool ComBancaDeImportacaoDasNotas { get; init; }

    /// <summary>Acrescenta à fase de resultado a banca de importação dos candidatos, que o processo de resultado importado exige.</summary>
    public bool ComBancaDeImportacaoDeCandidatos { get; init; }

    /// <summary>Faz a fase de resultado publicar o resultado preliminar e o definitivo, com o período de recurso e a banca de recursos, como o processo de resultado importado exige.</summary>
    public bool ComCicloDeRecurso { get; init; }

    /// <summary>No processo de resultado importado a fase de resultado não coleta inscrição; com isto ela coleta, para o teste que a recusa.</summary>
    public bool ComInscricaoNaFaseDeResultado { get; init; }
    public bool SemEtapas { get; init; }

    /// <summary>Acrescenta ao cronograma a fase INSCRICAO, ponto em que o catálogo situa os dados da inscrição.</summary>
    public bool ComDadosDaInscricao { get; init; }

    /// <summary>O formulário de inscrição nasce com os dados básicos do candidato; com isto ele nasce sem eles, para o teste que prova a recusa da publicação.</summary>
    public bool SemDadosBasicosNoFormularioDeInscricao { get; init; }

    /// <summary>De onde vêm os candidatos: ausente, o processo tem inscrição pelo sistema.</summary>
    public OrigemCandidatos Origem { get; init; } = OrigemCandidatos.InscricaoPropria;
    public Action<ProcessoSeletivo>? Complementar { get; init; }

    /// <summary>Falso deixa o FADA por declarar, para provar a recusa de quem publica sem declará-lo.</summary>
    public bool DeclaraOFada { get; init; } = true;

    public TipoProcessoSnapshot? Tipo { get; init; }
    public IReadOnlyList<ProdutoDaFase>? ProdutosDaFase { get; init; }
    public RegraRecursoFase? RegraDeRecursoDaFase { get; init; }
    public UnidadeResponsavelSnapshot? UnidadeResponsavel { get; init; }
    public Guid? UnidadeAdministradoraOrigemId { get; init; }
    public DateTimeOffset? FimDasInscricoes { get; init; }
    public DateTimeOffset? InicioDaFaseDeResultado { get; init; }
    public Guid? ProcessoSeletivoId { get; init; }

    /// <summary>A posição da fase de resultado no cronograma; a das fases adicionais é a que elas mesmas declaram.</summary>
    public int OrdemDaFaseDeResultado { get; init; } = 1;

    /// <summary>A origem do tipo de fase de resultado; ausente, uma nova, como na primeira semeadura do processo.</summary>
    public Guid? OrigemDaFaseDeResultado { get; init; }

    /// <summary>Fases que acompanham a de resultado no cronograma.</summary>
    public IReadOnlyList<FaseCronograma> FasesAdicionais { get; init; } = [];

    /// <summary>Etapas que acompanham a prova objetiva da fase de resultado.</summary>
    public IReadOnlyList<EtapaProcesso> EtapasAdicionais { get; init; } = [];
}

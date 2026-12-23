namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um certame divulgado com uma etapa de nota do ENEM, uma etapa sem ela e as edições declaradas, lido
/// pela versão divulgada. O processo vivo nunca é consultado: se um handler o consultasse, o teste
/// falharia.
/// </summary>
internal sealed class CenarioDoEnemDeTeste
{
    public Guid ProcessoId { get; } = Guid.CreateVersion7();

    public EtapaProcesso EtapaDoEnem { get; }

    public EtapaProcesso EtapaSemEnem { get; }

    public ICertameDivulgadoRepository Certame { get; }

    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();

    /// <summary>O registro de atos do processo, lido só quando o edital tem resultado preliminar da classificação.</summary>
    public IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();

    /// <summary>A versão divulgada do certame, a que apura as notas.</summary>
    public Guid VersaoId { get; }

    /// <summary>Oferta do edital no grupo Tecnológica, a 1ª opção dos inscritos de teste.</summary>
    public Guid OfertaTecnologica { get; } = Guid.CreateVersion7();

    /// <summary>Oferta do edital no grupo Humanística I, a 2ª opção dos inscritos de teste.</summary>
    public Guid OfertaHumanistica { get; } = Guid.CreateVersion7();

    /// <summary>Um instante depois do encerramento das inscrições do ato de teste.</summary>
    public static DateTimeOffset DepoisDoEncerramento { get; } = DivulgacaoDeTeste.FimDoPeriodo.AddDays(1);

    private readonly bool _periodoDaFaseCompleto;
    private readonly VersaoConfiguracao _versaoDivulgada;
    private readonly ConfiguracaoPublicada _configuracao;

    private readonly Dictionary<string, FaseCronograma> _fasesQueConsultamOInep = [];

    /// <summary>As edições declaradas usam a banca da etapa da nota.</summary>
    public CenarioDoEnemDeTeste(params string[] edicoesDivulgadas)
        : this(semFormularioDeInscricao: false, edicoesDivulgadas)
    {
    }

    public CenarioDoEnemDeTeste(bool semFormularioDeInscricao, params string[] edicoesDivulgadas)
        : this(semFormularioDeInscricao, true, edicoesDivulgadas)
    {
    }

    public CenarioDoEnemDeTeste(bool semFormularioDeInscricao, bool periodoDaFaseCompleto, params string[] edicoesDivulgadas)
    {
        _periodoDaFaseCompleto = periodoDaFaseCompleto;
        EtapaDoEnem = Etapa("Nota do ENEM", "NOTA_ENEM", notaDeOrigemNoEnem: true);
        EtapaSemEnem = Etapa("Prova objetiva", "PROVA_OBJETIVA", notaDeOrigemNoEnem: false);

        ConfiguracaoPublicada configuracao = MontarConfiguracao(semFormularioDeInscricao, edicoesDivulgadas);
        (VersaoConfiguracao versao, _) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        VersaoId = versao.Id;
        Certame = DivulgacaoDeTeste.Certame(ProcessoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, versao, configuracao);
        Processos.ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _versaoDivulgada = versao;
        _configuracao = configuracao;
    }

    /// <summary>A banca da etapa da nota para a edição declarada.</summary>
    public Guid BancaDaEdicao(string edicao) => _fasesQueConsultamOInep[edicao].BancasRequeridas.Single().Id;

    private FaseCronograma[] FasesQueConsultamOInep(string[] edicoes)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("fase_nota").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "NOTA_INEP", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(100, DepoisDoEncerramento.AddDays(-30), _periodoDaFaseCompleto ? DepoisDoEncerramento.AddDays(30) : null, UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], null), [ConfiguracaoComConsultaAoInepDeTeste.BancaDeImportacao("importacao")]).Value!;
        foreach (string edicao in edicoes) _fasesQueConsultamOInep[edicao] = fase;
        return [fase];
    }

    private ConfiguracaoPublicada MontarConfiguracao(bool semFormularioDeInscricao, string[] edicoesDivulgadas)
    {
        (_, ConfiguracaoPublicada modelo) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        OpcaoDoDado[] opcoes = [.. edicoesDivulgadas.Select((e, i) => OpcaoDoDado.Criar(EdicaoDoEnem.Dado, e, $"ENEM {e}", i + 1).Value!)];
        return new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. modelo.Cronograma.CronogramaFases, .. FasesQueConsultamOInep(edicoesDivulgadas)]),
            new AvaliacaoDeclarada([EtapaDoEnem, EtapaSemEnem], [.. modelo.Avaliacao.CriteriosDesempate], ClassificacaoPelosPesosDoEnem()),
            VagasDoEnem(modelo), new ExigenciasDeclaradas([.. modelo.Exigencias.DocumentosExigidos], []),
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta([.. modelo.Coleta.Itens], [.. modelo.Coleta.GruposColetados]), [.. modelo.Coleta.GruposColetados], [.. modelo.Coleta.Formularios.Where(f => !semFormularioDeInscricao || f.Codigo != FormularioDeTeste.FormularioDaInscricao)], [], opcoes, [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);
    }

    private VagasDeclaradas VagasDoEnem(ConfiguracaoPublicada modelo) => new(
        [
            ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("TECNOLOGICA", "Tecnológica"), ofertaCursoOrigemId: OfertaTecnologica),
            ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("HUMANISTICA_I", "Humanística I"), ofertaCursoOrigemId: OfertaHumanistica),
        ], new(1, false), modelo.Vagas.Fada is not null, modelo.Vagas.Fada, null, modelo.Vagas.AtendimentoEspecializado, null);

    /// <summary>
    /// O ato da banca autorizado na versão dada, ou na divulgada: a primeira fase do cronograma, a unidade que a conduz e uma
    /// banca. O tipo da fase é o da própria fase do cronograma.
    /// </summary>
    public AtoAutorizadoDaBanca AtoAutorizado(Guid? versaoId = null)
    {
        Guid versao = versaoId ?? VersaoId;
        FaseCronograma fase = _configuracao.Cronograma.CronogramaFases[^1];
        return new(versao, new UnidadeDaFase(fase.Id, Guid.CreateVersion7()), fase.TipoFaseOrigemId,
            VinculosDaBanca.From(fase.Id, Guid.CreateVersion7(), null, versao).Value!);
    }

    /// <summary>O resolvedor do escopo, que lê a versão vigente no instante dado.</summary>
    public ResolvedorDoEscopoDeNotasDoEnem Escopos(DateTimeOffset agora) =>
        new(new ConfiguracaoVigenteDoProcesso(Processos, Codecs), new RelogioFixo(agora));

    /// <summary>
    /// Uma retificação publicada, de número maior que o da divulgada, que passa a vigorar só em <paramref name="vigenteAPartirDe"/>:
    /// antes disso a versão vigente continua a divulgada, mas a de maior número é a retificada.
    /// </summary>
    public VersaoConfiguracao PublicarRetificacao(DateTimeOffset vigenteAPartirDe, DateTimeOffset fimDoPeriodo)
    {
        VersaoConfiguracao retificada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, retificada, _configuracao, fimDoPeriodo);
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Is<DateTimeOffset>(instante => instante < vigenteAPartirDe), Arg.Any<CancellationToken>()).Returns(_versaoDivulgada);
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Is<DateTimeOffset>(instante => instante >= vigenteAPartirDe), Arg.Any<CancellationToken>()).Returns(retificada);
        return retificada;
    }

    internal void ConfigurarEliminacao(ConfiguracaoClassificacao classificacao)
    {
        ConfiguracaoPublicada configuracao = new(_configuracao.Cronograma,
            new AvaliacaoDeclarada(_configuracao.Avaliacao.Etapas, _configuracao.Avaliacao.CriteriosDesempate, classificacao),
            _configuracao.Vagas, _configuracao.Exigencias, _configuracao.Coleta, _configuracao.DivulgacaoETaxa, _configuracao.IdentificadorLegivel);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, _versaoDivulgada, configuracao);
    }

    /// <summary>Uma retificação divulgada prorrogou as inscrições até o instante.</summary>
    public void ProrrogarInscricoesAte(DateTimeOffset fim) =>
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, _versaoDivulgada, _configuracao, fim);

    private static ConfiguracaoClassificacao ClassificacaoPelosPesosDoEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = RegrasDoCatalogoDeTeste.MediaPonderada.Referencia(),
            RegraArredondamento = RegrasDoCatalogoDeTeste.Truncar.Referencia(),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
            EscalaNotaFinal = 100m,
        }).Value!;

    public ConferenciaDoPreliminarDaClassificacao Preliminar() =>
        new(new LeituraDosCiclosDosItens(Atos, new DeclaracoesDeCicloNovoDasVersoes(Processos, Codecs)));

    /// <summary>Acrescenta ao edital divulgado a fase da classificação, com o resultado do papel dado, e o publica.</summary>
    public void PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", papel);
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("fase_classificacao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "CLASSIFICACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(101, DepoisDoEncerramento.AddDays(-30), DepoisDoEncerramento.AddDays(30), UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([produto], null, [TipoMotivoDeDecisao.Classificacao.Codigo()]), []).Value!;

        ConfiguracaoPublicada comClassificacao = new(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase, .. _configuracao.Cronograma.CronogramaFases]),
            _configuracao.Avaliacao, _configuracao.Vagas, _configuracao.Exigencias, _configuracao.Coleta, _configuracao.DivulgacaoETaxa, _configuracao.IdentificadorLegivel);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, _versaoDivulgada, comClassificacao);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        Atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([Publicado(fase, produto)]);
    }

    private AtoDoProcesso Publicado(FaseCronograma fase, ProdutoDaFase produto) =>
        AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), ProcessoId, produto.AtoCodigo, "Resultado da classificação", "1/2026", new DateOnly(2026, 1, 20),
                "Diretor do CEPS", "ceps", "ps-ficticio", Guid.CreateVersion7(), [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, produto), PublicacaoDoItemDoEdital.PrimeiroCiclo)),
            DepoisDoEncerramento).Value!;

    /// <summary>O processo vivo não pode ser lido: o escopo é o da versão divulgada.</summary>
    public void ProcessoVivoNaoFoiConsultado() =>
        _ = Processos.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);

    private static EtapaProcesso Etapa(string nome, string tipo, bool notaDeOrigemNoEnem) =>
        EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: nome, Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe(tipo), tipo, nome, admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: notaDeOrigemNoEnem, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: notaDeOrigemNoEnem ? "NOTA_INEP" : null),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null, FormaDeAvaliacao: notaDeOrigemNoEnem ? null : FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
}

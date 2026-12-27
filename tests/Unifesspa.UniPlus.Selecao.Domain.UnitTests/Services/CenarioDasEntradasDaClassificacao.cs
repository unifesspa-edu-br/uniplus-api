namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

/// <summary>
/// Um processo do ENEM com Fator de Atenuação e dois cursos, cujas versões publicadas o teste declara pelos dados que o
/// formulário coleta, e as inscrições enviadas nele, com a versão que cada uma fixou.
/// </summary>
internal sealed partial class CenarioDasEntradasDaClassificacao
{
    internal const string Fator = "SOLICITA_FATOR_ATENUACAO";
    internal static readonly Guid CursoA = Guid.CreateVersion7();
    internal static readonly Guid CursoB = Guid.CreateVersion7();
    internal static readonly DateTimeOffset Envio = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    internal static readonly DateOnly DataDaFaixaEtaria = new(2026, 3, 20);

    private static readonly DadosEdital Edital = DadosEdital.Criar("001/2026", Envio, Envio.AddDays(30), Guid.CreateVersion7()).Value!;

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly List<AtoDoProcesso> _atos = [];
    private readonly List<InscricaoParticipante> _inscricoes = [];
    private readonly Dictionary<Guid, RespostasLidas> _respostas = [];
    private readonly Dictionary<Guid, CodigosDeModalidadeDaInscricao> _modalidades = [];
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();

    /// <summary>Quantas opções de curso a próxima versão publicada admite.</summary>
    internal int OpcoesDeCurso { get; set; } = 2;

    /// <summary>Se a próxima versão publicada remaneja a vaga que sobra antes de oferecê-la à 2ª opção, ordem sem cálculo quando há duas.</summary>
    internal bool RemanejaAntesDaSegundaOpcao { get; set; }

    internal ILeitorDasInscricoesParticipantes Participantes { get; } = Substitute.For<ILeitorDasInscricoesParticipantes>();

    /// <summary>A próxima versão publicada ganha a fase que divulga o resultado preliminar da classificação.</summary>
    internal bool DivulgaResultado { get; set; }

    /// <summary>Os itens que a fase do resultado divulga.</summary>
    internal ProdutoDaFase[] ProdutosDoResultado { get; set; } = [Resultado];

    /// <summary>As edições do ENEM que a próxima versão publicada admite.</summary>
    internal string[] EdicoesDoEdital { get; set; } = [];

    /// <summary>A próxima versão publicada classifica por prova própria, sem a nota do ENEM.</summary>
    internal bool SemNotaDoEnem { get; set; }

    internal static readonly ProdutoDaFase Resultado = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

    internal IConfirmacoesDaImportacaoDasNotasRepository Confirmacoes { get; } = Substitute.For<IConfirmacoesDaImportacaoDasNotasRepository>();

    /// <summary>O que o sistema registrou da importação; sem nada registrado, até o teste dizer o contrário.</summary>
    internal DadosAtuaisDaImportacaoDasNotas DadosDaImportacao { get; set; } = new(null, null, null, Envio.AddDays(30));

    internal ILeitorDaEvidenciaDoRetornoDoInep Retornos { get; } = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();

    internal ILeitorDosConflitosDoRetornoDoInep Conflitos { get; } = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    internal IAvaliacoesDaEtapaReader Avaliacoes { get; } = Substitute.For<IAvaliacoesDaEtapaReader>();

    internal IProcessoSeletivoRepository Repositorio { get; private set; } = null!;

    internal Guid ProcessoId => _processoId;

    internal int CorrecoesPorAplicar { get; set; }

    internal ILeitorDasCorrecoesDoRecurso Correcoes { get; } = Substitute.For<ILeitorDasCorrecoesDoRecurso>();

    /// <summary>Os atos publicados no processo; nenhum, até o teste publicar um item.</summary>
    internal IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();

    internal ILeitorDoUltimoCalculoDaClassificacao Ultimos { get; } = Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>();

    internal ICalculosDaClassificacaoRepository Calculos { get; } = Substitute.For<ICalculosDaClassificacaoRepository>();

    /// <summary>Os eventos que o último pedido de confirmação emitiu.</summary>
    internal IReadOnlyList<object> Eventos { get; private set; } = [];

    /// <summary>Publica a versão seguinte, com os dados coletados e os critérios de desempate dados; a última publicada é a vigente.</summary>
    internal Guid Publicar(string[] coletados, params CriterioDesempate[] criterios) => Publicar(coletados, homologa: false, criterios);

    internal Guid Publicar(string[] coletados, bool homologa, params CriterioDesempate[] criterios)
    {
        VersaoConfiguracao versao = NovaVersao();
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(Configuracao(coletados, homologa, criterios), Edital,
            new string('a', 64), "America/Belem", null, null, new DadosDeCatalogoDaConfiguracaoPublicada(
                TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(), DadosDerivadosCongelados: new Dictionary<string, DadoDerivadoCongelado>()))));
        return versao.Id;
    }

    internal Guid PublicarSemLeitura()
    {
        VersaoConfiguracao versao = NovaVersao();
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new("Teste.VersaoIlegivel", "A versão não se lê.")));
        return versao.Id;
    }

    internal Guid Inscrever(Guid versao, OpcoesDeCursoDaInscricao opcoes, CodigosDeModalidadeDaInscricao? modalidades, params (string Dado, object Valor)[] respostas)
    {
        Guid id = Guid.CreateVersion7();
        _inscricoes.Add(new(id, $"{_inscricoes.Count + 1:D8}", versao, opcoes, Envio));
        _respostas[id] = new(id, 3, FormularioDaInscricao.Reidratar(versao,
            PreenchimentoDoCandidato.Criar(opcoes, respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));
        if (modalidades is not null) _modalidades[id] = modalidades;
        return id;
    }

    /// <summary>A inscrição passa a ter gravado o dado que o sistema calcula, com o valor dado.</summary>
    internal void Gravar(Guid inscricao, string dado, object valor)
    {
        FormularioDaInscricao formulario = _respostas[inscricao].Formulario;
        _respostas[inscricao] = _respostas[inscricao] with
        {
            Formulario = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, formulario.Preenchimento,
                new Dictionary<string, JsonElement> { [dado] = JsonSerializer.SerializeToElement(valor) }, formulario.DefinicoesDasRespostas, FormulariosDasRespostas.Vazio),
        };
    }

    internal void RetirarONumero(Guid inscricao) =>
        _inscricoes[_inscricoes.FindIndex(i => i.Id == inscricao)] = _inscricoes.Single(i => i.Id == inscricao) with { NumeroInscricao = null };

    internal async Task<Result<EntradasDaClassificacao>> LerAsync()
    {
        IProcessoSeletivoRepository processos = Processos();
        return await Leitura(processos).LerAsync(_processoId, await VigenteAsync(processos), CancellationToken.None);
    }

    /// <summary>Confere o cálculo da versão vigente sem a leitura das notas: serve quando a conferência não chega a ela.</summary>
    internal async Task<CalculoConferido> ConferirAntesDasNotasAsync(Guid produtoId, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        return (await Conferencia(processos, notas: null!)
            .ConferirAsync(_processoId, produtoId, await VigenteAsync(processos), instante, CancellationToken.None)).Value!;
    }

    /// <summary>Compara com a versão vigente um cálculo que leu a versão dada. Só serve quando a resposta vem antes da leitura das notas.</summary>
    internal async Task<CalculoComparado> CompararAntesDasNotasAsync(Guid versaoLida, int versaoDoCalculo, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        UltimoCalculoDaClassificacao ultimo = new(Guid.CreateVersion7(), 1, versaoLida, SituacaoDoCalculo.Concluido,
            new string('a', 64), new string('b', 64), Envio.AddDays(31), versaoDoCalculo);
        return (await new ComparacaoDoCalculoComOsDadosAtuais(Conferencia(processos, notas: null!)).CompararAsync(
            _processoId, Guid.CreateVersion7(), await VigenteAsync(processos), ultimo, instante, CancellationToken.None)).Value!;
    }

    /// <summary>Pede o cálculo com o acesso decidido na versão dada. Só serve quando a recusa vem antes da leitura das notas.</summary>
    internal async Task<Result<RegistroDaClassificacao>> PedirCalculoAsync(Guid versaoAutorizada, Guid produtoId, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-ficticia");
        CalculoDaClassificacaoDoItem calculo = new(Conferencia(processos, notas: null!), ocorrencias: null!, ultimos: null!, gravacao: null!);
        Result<RegistroDaClassificacao> resultado = await CalcularClassificacaoCommandHandler.Handle(
            new(_processoId, new(produtoId, versaoAutorizada, new(Guid.CreateVersion7(), Guid.CreateVersion7()))), processos,
            new ConfiguracaoVigenteDoProcesso(processos, _codecs), calculo, usuario, new RelogioFixo(instante), CancellationToken.None);
        await processos.Received(1).TravarParaCalcularAClassificacaoAsync(_processoId, Arg.Any<CancellationToken>());
        return resultado;
    }

    /// <summary>Confere o cálculo da versão vigente, lendo as notas.</summary>
    internal async Task<CalculoConferido> ConferirAsync(Guid produtoId, DateTimeOffset instante)
    {
        IProcessoSeletivoRepository processos = Processos();
        return (await Conferencia(processos, Notas()).ConferirAsync(
            _processoId, produtoId, await VigenteAsync(processos), instante, CancellationToken.None)).Value!;
    }

    /// <summary>Confirma o fim da importação da etapa com o acesso decidido na versão dada, lendo as notas.</summary>
    internal async Task<Result<RegistroDaImportacaoConfirmada>> ConfirmarAsync(
        Guid versaoAutorizada, DateTimeOffset instante, IVerificadorDeAcesso verificador, IUnitOfWork unidade)
    {
        Repositorio = Processos();
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-ficticia");
        ConfirmacaoDoFimDaImportacaoDasNotas confirmacao = new(new ConfiguracaoVigenteDoProcesso(Repositorio, _codecs),
            Conferencia(Repositorio, Notas()), Confirmacoes, verificador, unidade, usuario, new RelogioFixo(instante));
        (Result<RegistroDaImportacaoConfirmada> resposta, IEnumerable<object> eventos) = await ConfirmarImportacaoDasNotasCommandHandler.Handle(
            new(_processoId, ProcessosDeTeste.EtapaDoEnem.Id, Ato(versaoAutorizada)),
            Repositorio, Substitute.For<IComposicaoDaBancaRepository>(), confirmacao, CancellationToken.None);
        Eventos = [.. eventos];
        return resposta;
    }

    /// <summary>Entrega ao consumidor a mensagem de uma confirmação, no instante dado.</summary>
    internal async Task ConsumirAsync(ImportacaoDasNotasConfirmada mensagem, DateTimeOffset instante, IUnitOfWork unidade)
    {
        IProcessoSeletivoRepository processos = Repositorio = Processos();
        Atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_atos);
        LeituraDaOcorrenciaDoItem ocorrencias = new(new(Atos, new(processos, _codecs)));
        ILeitorDosDadosAtuaisDaImportacaoDasNotas dados = Substitute.For<ILeitorDosDadosAtuaisDaImportacaoDasNotas>();
        dados.LerAsync(default, default, default, default).ReturnsForAnyArgs(_ => DadosDaImportacao);
        IGravacaoDosDadosCalculados gravacao = Substitute.For<IGravacaoDosDadosCalculados>();
        gravacao.TentarAvancarRevisoesAsync(default!, default).ReturnsForAnyArgs(true);
        CalculoDaClassificacaoDoItem calculo = new(Conferencia(processos, Notas()), ocorrencias, Ultimos, new(Calculos, gravacao, unidade));
        CalculoDaClassificacaoAposAConfirmacao aposAConfirmacao = new(Confirmacoes, new(processos, _codecs),
            new(Confirmacoes, dados), ocorrencias, calculo, new RelogioFixo(instante));
        await ImportacaoDasNotasConfirmadaHandler.Handle(mensagem, processos, aposAConfirmacao, NullLogger.Instance, CancellationToken.None);
    }

    /// <summary>Registra a publicação, no primeiro ciclo, de um item que a versão vigente declara.</summary>
    internal async Task PublicarItemAsync(ProdutoDaFase produto)
    {
        ConfiguracaoPublicada configuracao = (await VigenteAsync(Processos())).Configuracao;
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas)[produto.Id];
        _atos.Add(AtoDoProcesso.Registrar(new(Guid.CreateVersion7(), _processoId, "RESULTADO", "Resultado", "3/2026", new DateOnly(2026, 4, 11),
            "Direção do CEPS", "ceps", "psr-2027", Guid.CreateVersion7(), [], PublicacaoDoItemDoEdital.Original(item, 1), null, null), Envio.AddDays(32)).Value!);
    }

    private static AtoAutorizadoDaBanca Ato(Guid versao)
    {
        Guid fase = Guid.CreateVersion7();
        return new(versao, new(fase, Guid.CreateVersion7()), Guid.CreateVersion7(),
            VinculosDaBanca.From(fase, Guid.CreateVersion7(), ProcessosDeTeste.EtapaDoEnem.Id, versao).Value!);
    }

    private ConferenciaDoCalculoDaClassificacao Conferencia(IProcessoSeletivoRepository processos, LeituraDasNotasDaClassificacao notas)
    {
        ILeitorDosDadosAtuaisDaImportacaoDasNotas dados = Substitute.For<ILeitorDosDadosAtuaisDaImportacaoDasNotas>();
        dados.LerAsync(_processoId, ProcessosDeTeste.EtapaDoEnem.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => DadosDaImportacao);
        Correcoes.ContarPorAplicarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => CorrecoesPorAplicar);
        return new(Leitura(processos), notas, new(Confirmacoes, dados), new ResolvedorFusoDeTeste(), Correcoes);
    }

    private LeituraDasNotasDaClassificacao Notas() => new(Retornos, new(Avaliacoes, Conflitos));

    private sealed class RelogioFixo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private IProcessoSeletivoRepository Processos()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_versoes);
        processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(_versoes[^1]);
        return processos;
    }

    private async Task<ConfiguracaoVigente> VigenteAsync(IProcessoSeletivoRepository processos) =>
        (await new ConfiguracaoVigenteDoProcesso(processos, _codecs).LerAsync(_processoId, Envio, CancellationToken.None)).Value!;

    private LeituraDasEntradasDaClassificacao Leitura(IProcessoSeletivoRepository processos)
    {
        Participantes.LerAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_inscricoes);
        return new(Participantes, new(new(processos, _codecs), Leitor(), new(processos, _codecs), new ResolvedorFusoDeTeste()), Comprovantes());
    }

    private ILeitorDasRespostasDasInscricoes Leitor()
    {
        ILeitorDasRespostasDasInscricoes leitor = Substitute.For<ILeitorDasRespostasDasInscricoes>();
        leitor.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(id => SoAsPedidas(_respostas[id], chamada.Arg<RespostasPedidas>()))]);
        return leitor;
    }

    // Como a leitura do banco: a resposta que ninguém pediu não vem, e o teste percebe o pedido que faltou.
    private static RespostasLidas SoAsPedidas(RespostasLidas gravadas, RespostasPedidas pedidas)
    {
        FormularioDaInscricao formulario = gravadas.Formulario;
        return gravadas with
        {
            Formulario = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId,
                PreenchimentoDoCandidato.Criar(formulario.Preenchimento.Opcoes,
                    formulario.Preenchimento.Respostas.Where(r => pedidas.Dados.Contains(r.Key)).ToDictionary(StringComparer.Ordinal), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
                formulario.Derivados, formulario.DefinicoesDasRespostas, FormulariosDasRespostas.Vazio),
        };
    }

    private IComprovanteDaInscricaoRepository Comprovantes()
    {
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_modalidades);
        return comprovantes;
    }

    private VersaoConfiguracao NovaVersao()
    {
        DocumentoCongelado documento = new([1], "0.0.10", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(_processoId, documento, Guid.CreateVersion7(), "sub", Envio)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "sub", Envio);
        _versoes.Add(versao);
        return versao;
    }

    private FaseCronograma FaseDoResultado() => FaseCronograma.Reidratar(ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(3, Envio.AddDays(40), Envio.AddDays(41), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(ProdutosDoResultado, null, ["CLASSIFICACAO"], null), [], null);

    private ConfiguracaoPublicada Configuracao(string[] coletados, bool homologa, CriterioDesempate[] criterios)
    {
        VagasDeclaradas vagas = Vagas();
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FormularioProcesso formulario = Formulario(inscricao);
        return new(
            new(ConfiguracaoPublicadaDeTeste.Localidade, null, Fases(inscricao, homologa)),
            Avaliacao(Declaracao, [SemNotaDoEnem ? Etapa("PROVA", doEnem: false) : EtapaDoEnem], criterios).Para(vagas),
            vagas,
            new([], []),
            new([.. coletados.Select((dado, ordem) => DadoColetadoDeTeste.Coletando(dado, ordem).DoTipo(dado == "DATA_NASCIMENTO" ? TipoDeCampo.Data : TipoDeCampo.SimOuNao)
                .NaSecao(FormularioDeTeste.Secao).NoFormulario(formulario).Construir())], [], [formulario], [], Edicoes(), [], null),
            new(null, null), null)
        {
            DatasDeReferenciaDosDados = [new("FAIXA_ETARIA", DataDaFaixaEtaria, null)],
        };
    }

    private static FormularioProcesso Formulario(FaseCronograma inscricao) =>
        FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            CronogramaDoProcesso.Do([inscricao]), null, FormularioDeTeste.Paginas()).Value!;

    // O número de opções fica à parte: a regra do momento é a de quem tem uma só quando se remaneja antes.
    private VagasDeclaradas Vagas()
    {
        VagasDeclaradas cursos = ComGrupoDeArea(Cursos(RemanejaAntesDaSegundaOpcao ? 1 : OpcoesDeCurso, [new Linha("AC", 1)], CursoA, CursoB));
        return ComFator(new(cursos.DistribuicaoVagas, new(OpcoesDeCurso, false), cursos.AplicaFada, cursos.Fada, null, null, cursos.Preenchimento));
    }

    private OpcaoDoDado[] Edicoes() =>
        [.. EdicoesDoEdital.Select(static (ano, ordem) => OpcaoDoDado.Criar(EdicaoDoEnem.Dado, ano, ano, ordem).Value!)];

    private FaseCronograma[] Fases(FaseCronograma inscricao, bool homologa) =>
        [inscricao, .. homologa ? [FaseQueHomologa()] : Array.Empty<FaseCronograma>(), .. DivulgaResultado ? [FaseDoResultado()] : Array.Empty<FaseCronograma>()];

    // A leitura das notas exige o grupo de área do ENEM em toda oferta.
    private static VagasDeclaradas ComGrupoDeArea(VagasDeclaradas vagas) => new(
        [.. new[] { CursoA, CursoB }.Select(static curso => ApoioDasModalidadesOfertadas.Oferta(curso,
            [DistribuicaoDeVagasDeTeste.Fixada("AC", 1)], OfertaCursoDeTeste.Medicina, 1, ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas")))],
        vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, null, null, vagas.Preenchimento);

    internal static FaseCronograma FaseQueHomologa() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("homologacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO", Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: Envio.AddDays(20), Fim: Envio.AddDays(30), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(produtos:
            [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, Unifesspa.UniPlus.Selecao.Domain.Enums.PapelDaPublicacaoPrevista.Definitivo)]), []).Value!;
}

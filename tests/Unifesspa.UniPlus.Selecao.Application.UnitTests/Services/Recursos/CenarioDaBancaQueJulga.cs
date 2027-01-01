namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um recurso contra a classificação, encaminhado à banca de três integrantes do edital publicado em produção, com quórum de dois
/// votos. O prazo de recurso terminou no dia 1, o relógio está no dia 2 e quem atua é a presidência, com acesso permitido. Com
/// outro tipo de decisão, o recurso contesta essa decisão da mesma fase; na da classificação a proposta não melhora o resultado.
/// As três pessoas estão em exercício na banca e nenhuma tem inscrição no processo.
/// </summary>
internal sealed class CenarioDaBancaQueJulga
{
    internal static readonly Guid BancaId = Guid.CreateVersion7();
    internal static readonly DateTimeOffset FimDoPrazo = BancaDeTeste.Dia(1);
    internal static readonly TextoSensivelCifrado JustificativaCifrada = TextoSensivelCifrado.Reidratar([1]);
    internal const string Justificativa = "Justificativa fictícia.";
    internal const string NomeDeQuemRecorre = PersonasDeTeste.NomeSocialFernandaDrumond;
    internal const int NumeroDaChamada = 2;

    private readonly Dictionary<Guid, PrazoDaDecisaoRecorrida> _prazoDasDecisoes = [];
    private readonly Dictionary<Guid, int> _porConcluir = [];

    internal CenarioDaBancaQueJulga(byte[]? edital = null, IRegistroCodecsEnvelope? leituraDoEdital = null,
        TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.Classificacao, DecisaoContestada? contestada = null)
    {
        Origem.ContestaFaltaDeEnvioAsync(default!, default).ReturnsForAnyArgs(Result<bool>.Success(false));
        Julgamento = AbrirContra(contestada ?? ForaDeChamada(tipo));
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        VersaoRegente = RecursoContraAClassificacaoDoPsr.Edital(Julgamento.ProcessoSeletivoId, edital ?? EditalComABanca());
        Ato = new(VersaoRegente.Id, new UnidadeDaFase(Guid.CreateVersion7(), Guid.CreateVersion7()), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), BancaId, null, VersaoRegente.Id).Value!);
        ReceberEEncaminhar();
        Montagem = new(new ConfiguracaoVigenteDoProcesso(Processos, leituraDoEdital ?? new EnvelopeCodec()), Inicios, Composicoes,
            Designacoes, new MotivosDoJulgamento(Motivos, Origem), Usuario, new QuemAvaliouAPessoa(Avaliacoes, Resultados, Convocacoes, Agenda));
        ResponderPeloCifrador();
        ResponderAsLeituras();
        PrepararAcessoDaPresidencia();
    }

    private void PrepararAcessoDaPresidencia()
    {
        Atua(Presidencia);
        Permitir(ResultadoDoAcesso.Permitido);
    }

    private void ResponderPelaInscricao()
    {
        AvaliacoesDasNotas.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([], []));
        Numeros.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, NumeroDe));
        Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [Julgamento.InscricaoId] = NomeDeQuemRecorre });
        Chamadas.DoProcessoAsync(Julgamento.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(_ => Julgamento.ChamadaId is { } chamada
            ? [new ChamadaPublicadaView(chamada, NumeroDaChamada, HabilitacaoComRecursoDeTeste.ChaveDaFase, VersaoRegente.Id,
                BancaDeTeste.Dia(0), BancaDeTeste.Dia(0), BancaDeTeste.Dia(1), Excluida: false)]
            : []);
    }

    internal static string NumeroDe(Guid inscricaoId) => inscricaoId.ToString("N")[^12..];

    private void ResponderPeloCifrador()
    {
        Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(JustificativaCifrada);
        Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>()).Returns(TextoSensivel.Criar(Justificativa));
    }

    private void ReceberEEncaminhar()
    {
        Receber(FimDoPrazo);
        Julgamento.Encaminhar(BancaId, VersaoRegente.Id, BancaDeTeste.Dia(0));
    }

    private static JulgamentoDeRecurso AbrirContra(DecisaoContestada contestada) =>
        JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), contestada, BancaDeTeste.Dia(0));

    private static DecisaoContestada ForaDeChamada(TipoMotivoDeDecisao tipo) =>
        DecisaoContestada.Criar(RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao.Lugar, tipo, alvo: null, chamadaId: null);

    internal BancaDeTeste Banca { get; } = new(BancaId);
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal VersaoConfiguracao VersaoRegente { get; }
    internal AtoAutorizadoDaBanca Ato { get; set; }
    internal MontagemDaAtuacaoNoJulgamento Montagem { get; }
    internal AcessoAoJulgamentoDaBanca AcessoAoJulgamento =>
        new(Acesso, new AcessoAsInscricoesExibidas(Acesso), Julgamentos, Montagem, Inicios);
    internal LeituraDoContextoDasNotas? LeituraDasNotas { get; set; }
    internal DadosProtegidosDoJulgamento Protegidos => new(Numeros, Identificacao, Chamadas, Montagem, Cifrador,
        LeituraDasNotas ?? LeituraSemNotas(), NullLogger<DadosProtegidosDoJulgamento>.Instance);
    private LeituraDoContextoDasNotas LeituraSemNotas() => new(new(Processos, new EnvelopeCodec()),
        Substitute.For<IInscritosDaEdicaoDoEnem>(), Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(),
        new(AvaliacoesDasNotas, Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));
    private IAvaliacoesDaEtapaReader AvaliacoesDasNotas { get; } = Substitute.For<IAvaliacoesDaEtapaReader>();
    internal INumerosDasInscricoes Numeros { get; } = Substitute.For<INumerosDasInscricoes>();
    internal IIdentificacaoDasInscricoes Identificacao { get; } = Substitute.For<IIdentificacaoDasInscricoes>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal FakeTimeProvider Relogio { get; } = new(BancaDeTeste.Dia(2));
    internal JulgamentoDeRecurso Julgamento { get; }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IJulgamentosDeRecurso Julgamentos { get; } = Substitute.For<IJulgamentosDeRecurso>();
    internal IPrazoDeRecursoRepository Prazos { get; } = Substitute.For<IPrazoDeRecursoRepository>();
    internal IReexamesDosRecursos Reexames { get; } = Substitute.For<IReexamesDosRecursos>();
    private InicioDosJulgamentos Inicios => new(Prazos, Reexames);
    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();
    internal IUserContext Usuario { get; } = Substitute.For<IUserContext>();
    internal ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();
    // A leitura tem testes próprios: aqui o resultado contestado é o comum, salvo quando o teste diz outra coisa.
    internal IOrigemDoResultadoContestado Origem { get; } = Substitute.For<IOrigemDoResultadoContestado>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IInscricaoDoSujeitoNoProcesso Inscricoes { get; } = Substitute.For<IInscricaoDoSujeitoNoProcesso>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal IResultadosDasAvaliacoesRepository Resultados { get; } = Substitute.For<IResultadosDasAvaliacoesRepository>();
    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();

    /// <summary>A banca que identifica a análise documental, no cenário do recurso de uma chamada.</summary>
    internal Guid PrimeiraBancaDaAnalise { get; private set; }

    /// <summary>
    /// O recurso contra a análise documental de uma chamada, julgado pela banca de recursos da fase, que declara ou não o
    /// impedimento de quem avaliou.
    /// </summary>
    internal static CenarioDaBancaQueJulga DeUmaChamada(bool impede = true, bool umaSoPessoa = false)
    {
        HabilitacaoComRecursoDeTeste habilitacao = new();
        ConfiguracaoPublicada configuracao = umaSoPessoa
            ? ComEscolhaDoAvaliador(habilitacao.Publicar(impede, idDaBanca: BancaId, regra: RegraDeUmaSoPessoa()))
            : habilitacao.Publicar(impede, idDaBanca: BancaId);
        CenarioDaBancaQueJulga cenario = new(leituraDoEdital: LeituraDe(configuracao), contestada: DecisaoContestada.Criar(
            LugarDaDecisao.DaEtapa(habilitacao.Documental), TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, Guid.CreateVersion7()));
        cenario.PrimeiraBancaDaAnalise = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == habilitacao.Documental).Bancas.Single().Id;
        cenario.Ato = cenario.Ato with { UmaSoPessoaDecide = umaSoPessoa };
        return cenario;
    }

    private static ConfiguracaoPublicada ComEscolhaDoAvaliador(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas).Single(static banca => banca.Id == BancaId)
            .DeclararDistribuicaoDosCadastros(limite: null, "ESCOLHA_DO_AVALIADOR", "banca").IsSuccess
            ? configuracao
            : throw new InvalidOperationException("A forma de atribuição foi recusada.");

    private static IRegistroCodecsEnvelope LeituraDe(ConfiguracaoPublicada configuracao)
    {
        IRegistroCodecsEnvelope leitura = Substitute.For<IRegistroCodecsEnvelope>();
        leitura.LeAVersao(Arg.Any<string>()).Returns(true);
        leitura.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(pedido =>
        {
            EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(pedido.Arg<VersaoConfiguracao>()).ValorEsperado();
            return Result<EnvelopeReidratado>.Success(new(
                configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo));
        });
        return leitura;
    }

    /// <summary>A análise documental da pessoa que recorre, avaliada pelas contas informadas.</summary>
    internal void Avaliaram(params PessoaDaBanca[] quem) => AnalisesDaChamada((Julgamento.InscricaoId, quem));

    /// <summary>As análises documentais da chamada, uma por inscrição informada, cada uma com quem a avaliou.</summary>
    internal void AnalisesDaChamada(params (Guid InscricaoId, PessoaDaBanca[] Quem)[] analises)
    {
        AvaliacaoNaAnalise[] avaliacoes = [.. analises.Select(analise => new AvaliacaoNaAnalise(
            Guid.CreateVersion7(), PrimeiraBancaDaAnalise, Guid.CreateVersion7(), null, analise.InscricaoId))];
        Avaliacoes.ListarDasInscricoesAsync(
            new(Julgamento.ProcessoSeletivoId, VersaoRegente.Id, Julgamento.ChamadaId!.Value),
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(avaliacoes);
        ILookup<Guid, PessoaDaBanca> pessoas = avaliacoes.Zip(analises)
            .SelectMany(static par => par.Second.Quem.Select(pessoa => (par.First.AvaliacaoId, Pessoa: pessoa)))
            .ToLookup(static par => par.AvaliacaoId, static par => par.Pessoa);
        Avaliacoes.ListarQuemAvaliouAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(pessoas);
    }

    /// <summary>A pessoa que recorre não concluiu o envio, e o preliminar publicado registra isso.</summary>
    internal void NaoConcluiuOEnvio()
    {
        Guid convocacaoId = Guid.CreateVersion7();
        Convocacoes.DaInscricaoAsync(Julgamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
        [
            new ConvocacaoView(convocacaoId, Julgamento.ChamadaId!.Value, Julgamento.InscricaoId, 1, Julgamento.ProcessoSeletivoId,
                HabilitacaoComRecursoDeTeste.ChaveDaFase, VersaoRegente.Id, new(BancaDeTeste.Dia(0), BancaDeTeste.Dia(1)),
                new(Guid.CreateVersion7(), "AC", "Ampla concorrência")),
        ]);
        Resultados.NaoConcluiuOEnvioAsync(Julgamento.InscricaoId, convocacaoId, Arg.Any<CancellationToken>()).Returns(true);
    }

    internal static byte[] EditalComABanca() =>
        RecursoContraAClassificacaoDoPsr.ComBancasDeRecurso(CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr), BancaId);

    /// <summary>O mesmo edital, com a banca decidindo por ato individual, sem votação.</summary>
    internal static byte[] EditalDeUmaSoPessoa()
    {
        JsonObject edital = JsonNode.Parse(EditalComABanca())!.AsObject();
        JsonNode banca = edital["cronogramaFases"]!["fases"]!.AsArray().SelectMany(static fase => fase!["bancasRequeridas"]?.AsArray() ?? [])
            .Single(static banca => banca!["id"]!.GetValue<string>() == BancaId.ToString())!;
        JsonNode regra = banca["regraDeDeliberacao"]!;
        regra["modo"] = "ATO_INDIVIDUAL";
        foreach (string campo in new[] { "criterio", "desempate", "encerramento", "quorum" }) { regra[campo] = null; }
        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }

    /// <summary>
    /// A banca em que uma só pessoa decide, na versão vigente, que é a mesma que rege o julgamento. A forma de atribuição é a
    /// informada; o edital publicado em produção é anterior a ela, e quem a declara é a leitura dele.
    /// </summary>
    internal static CenarioDaBancaQueJulga DeUmaSoPessoa(
        TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.AnaliseDocumental, string? forma = "ESCOLHA_DO_AVALIADOR")
    {
        CenarioDaBancaQueJulga cenario = new(EditalDeUmaSoPessoa(), ComForma(forma), tipo);
        cenario.Ato = cenario.Ato with { UmaSoPessoaDecide = true };
        return cenario;
    }

    private static IRegistroCodecsEnvelope ComForma(string? forma)
    {
        IRegistroCodecsEnvelope leitura = Substitute.For<IRegistroCodecsEnvelope>();
        leitura.LeAVersao(Arg.Any<string>()).Returns(true);
        leitura.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(pedido => Declarando(pedido.Arg<VersaoConfiguracao>(), forma));
        return leitura;
    }

    private static Result<EnvelopeReidratado> Declarando(VersaoConfiguracao versao, string? forma)
    {
        Result<EnvelopeReidratado> edital = new EnvelopeCodec().Reidratar(versao);
        BancaRequerida banca = edital.ValorEsperado().Configuracao.Cronograma.CronogramaFases
            .SelectMany(static fase => fase.BancasRequeridas).Single(static banca => banca.Id == BancaId);
        return banca.DeclararDistribuicaoDosCadastros(limite: null, forma, "banca").IsSuccess
            ? edital
            : throw new InvalidOperationException($"A forma de atribuição '{forma}' foi recusada.");
    }

    /// <summary>Responde à permissão informada com outro resultado; chame depois de <see cref="Permitir"/>.</summary>
    internal void Negar(PermissaoSelecao permissao)
    {
        Acesso.AvaliarAsync(permissao.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(pedido => DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, pedido.Arg<PermissionRequirement>(), pedido.Arg<ResourceContext?>()));
        Acesso.PodeAsync(permissao.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Negado);
    }

    /// <summary>Reúne ao julgamento, o do cenário se outro não for dado, um recurso cujo prazo termina no instante informado.</summary>
    internal void Receber(DateTimeOffset fimDoPrazo, JulgamentoDeRecurso? julgamento = null)
    {
        JulgamentoDeRecurso destino = julgamento ?? Julgamento;
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(destino);
        _prazoDasDecisoes[recorrida.Id] = new(fimDoPrazo, fimDoPrazo, VersaoRegente.Id);
        destino.Receber(recorrida);
    }

    /// <summary>Deixa um documento reenviado por reexaminar em cada recurso do julgamento informado ou no do cenário.</summary>
    internal void AguardarReexame(JulgamentoDeRecurso? julgamento = null)
    {
        foreach (RecursoDoJulgamento recurso in (julgamento ?? Julgamento).Recursos)
        {
            _porConcluir[recurso.DecisaoRecorridaId] = 1;
        }
    }

    internal void ConcluirReexame() => _porConcluir.Clear();

    /// <summary>Registra a proposta direto no julgamento, sem passar pelo comando.</summary>
    internal PropostaDoJulgamento Propor() => Julgamento.Propor(new(
        new(Presidencia.Pessoa, Banca.LugaresNoDia(2), JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)),
        new(FimDoPrazo, DocumentosPorConcluir: 0))).ValorEsperado();

    /// <summary>Entrega o recurso à pessoa direto no julgamento, sem passar pelo comando.</summary>
    internal AtribuicaoDoJulgamento Entregar(DesignacaoNaBanca quem) => Julgamento.Assumir(new(
        new(quem.Pessoa, Banca.LugaresNoDia(2), RegraDeUmaSoPessoa(), BancaDeTeste.Dia(2)),
        new(FimDoPrazo, DocumentosPorConcluir: 0))
    {
        DesignacaoDeQuemAtuaId = quem.Id,
        Distribuicao = DistribuicaoDosCadastrosDaBanca.Criar(null, "ESCOLHA_DO_AVALIADOR", "banca").ValorEsperado(),
    }).ValorEsperado();

    private static RegraDeDeliberacao RegraDeUmaSoPessoa() => RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: 3, Suplentes: 0, new(null, null, null, null, null),
        TemVicePresidente: true)).ValorEsperado();

    internal Task<Result<ReciboDaPropostaDoJulgamentoDto>> RegistrarPropostaAsync(AtoAutorizadoDaBanca? ato = null) =>
        RegistrarPropostaDoJulgamentoCommandHandler.Handle(new(Alvo(julgamentoId: null) with { Ato = ato ?? Ato }), SobTrava(), Gravacao(),
            LeituraSemNotas(), CancellationToken.None);

    /// <summary>A proposta votada pela presidência e pelo integrante no mesmo sentido, com a votação encerrada.</summary>
    internal async Task<PropostaDoJulgamento> VotarPropostaAsync(SentidoDoMotivo sentido)
    {
        PropostaDoJulgamento proposta = Propor();
        await VotarAsync(Integrante, sentido.Codigo()).ConfigureAwait(false);
        await VotarAsync(Presidencia, sentido.Codigo()).ConfigureAwait(false);
        (await EncerrarAsync().ConfigureAwait(false)).ValorEsperado();
        return proposta;
    }

    /// <summary>Um motivo do cadastro que o processo escolheu; sem tipo e lugar informados, é o da decisão contestada.</summary>
    internal MotivoDeDecisaoDoProcesso Motivo(SentidoDoMotivo sentido, TipoMotivoDeDecisao? tipo = null, LugarDaDecisao? lugar = null) =>
        MotivoDeDecisaoDoProcesso.Copiar(Julgamento.ProcessoSeletivoId, lugar ?? Julgamento.Contestada.Lugar,
            MotivoDeDecisao.Criar(new CamposDoMotivo(
                (tipo ?? Julgamento.Contestada.TipoDeDecisao).Codigo(), "MOTIVO_DE_TESTE", "Motivo fictício", null, sentido)).ValorEsperado(),
            versaoDeEntrada: 1, justificativa: null);

    /// <summary>Os motivos que o processo escolheu na versão que rege o julgamento.</summary>
    internal void Escolher(params MotivoDeDecisaoDoProcesso[] motivos) =>
        Motivos.ListarDaVersaoPublicadaAsync(Julgamento.ProcessoSeletivoId, VersaoRegente.NumeroVersao, Arg.Any<CancellationToken>()).Returns(motivos);

    /// <summary>A pessoa que faz os próximos pedidos.</summary>
    internal void Atua(DesignacaoNaBanca quem)
    {
        Usuario.Issuer.Returns(quem.Pessoa.Emissor);
        Usuario.UserId.Returns(quem.Pessoa.ContaId);
        Usuario.NomeCompleto.Returns($"Pessoa de Teste {quem.Pessoa.ContaId}");
    }

    internal void Permitir(ResultadoDoAcesso resultado)
    {
        Acesso.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(pedido => DecisaoDeAcessoDeTeste.Tomada(resultado, pedido.Arg<PermissionRequirement>(), pedido.Arg<ResourceContext?>()));
        Acesso.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(resultado);
    }

    internal Task<Result<JulgamentoDeRecursoParaABancaDto>> ConsultarAsync(Guid? julgamentoId = null) =>
        ObterJulgamentoDeRecursoDaBancaQueryHandler.Handle(new(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id),
            Julgamentos, Montagem, AcessoAoJulgamento, Relogio, Protegidos, CancellationToken.None);

    /// <summary>Abre o recurso no instante do relógio ou no informado.</summary>
    internal Task<Result<RecursoAbertoPelaBanca>> AbrirRecursoAsync(Guid? julgamentoId = null, DateTimeOffset? instante = null) =>
        AcessoAoJulgamento.AbrirRecursoAsync(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id,
            instante ?? Relogio.GetUtcNow(), CancellationToken.None);

    internal Task<Result<IReadOnlyList<PessoaQuePodeReceberORecursoDto>>> ListarPessoasAsync(Guid? julgamentoId = null) =>
        ListarPessoasQuePodemReceberORecursoQueryHandler.Handle(new(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id),
            Julgamentos, Montagem, new ConferenciaDoDestino(Designacoes, Inscricoes), Composicoes, Relogio, CancellationToken.None);

    internal Task<Result<ReciboDoVotoDto>> VotarAsync(string? sentido, Guid? propostaId = null, Guid? julgamentoId = null) =>
        VotarNoJulgamentoCommandHandler.Handle(
            new(Alvo(julgamentoId), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), sentido),
            SobTrava(), Gravacao(), CancellationToken.None);

    internal async Task VotarAsync(DesignacaoNaBanca quem, string sentido)
    {
        Atua(quem);
        (await VotarAsync(sentido).ConfigureAwait(false)).ValorEsperado();
    }

    internal Task<Result<ReciboDoEncerramentoDaVotacaoDto>> EncerrarAsync(Guid? propostaId = null) =>
        EncerrarVotacaoDoJulgamentoCommandHandler.Handle(
            new(Alvo(julgamentoId: null), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7()), SobTrava(), Gravacao(), CancellationToken.None);

    internal Task<Result<ReciboDaDevolucaoDaPropostaDto>> DevolverAsync(string? justificativa = Justificativa, Guid? propostaId = null) =>
        DevolverPropostaDoJulgamentoCommandHandler.Handle(
            new(Alvo(julgamentoId: null), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), justificativa),
            SobTrava(), Cifrador, Gravacao(), CancellationToken.None);

    internal async Task<Result<ReciboDaDecisaoDoRecursoDto>> DecidirAsync(
        Guid? motivoId, string? justificativa = Justificativa, Guid? propostaId = null, IReadOnlyList<string>? itens = null) =>
        (await DecidirComEventosAsync(motivoId, justificativa, propostaId, itens).ConfigureAwait(false)).Resposta;

    internal Task<(Result<ReciboDaDecisaoDoRecursoDto> Resposta, IEnumerable<object> Eventos)> DecidirComEventosAsync(
        Guid? motivoId, string? justificativa = Justificativa, Guid? propostaId = null, IReadOnlyList<string>? itens = null) =>
        DecidirJulgamentoDeRecursoCommandHandler.Handle(
            new(Alvo(julgamentoId: null), new(propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), motivoId, justificativa, itens)),
            SobTrava(), Montagem, Cifrador, Gravacao(), CancellationToken.None);


    internal AlvoDoAtoNoJulgamento Alvo(Guid? julgamentoId) => new(Julgamento.ProcessoSeletivoId, Ato, julgamentoId ?? Julgamento.Id);

    internal JulgamentoSobTrava SobTrava() => new(Processos, Composicoes, Acesso, Julgamentos, Montagem, Relogio);

    internal GravacaoDoJulgamento Gravacao() => new(Julgamentos, UnidadeDeTrabalho);

    private void ResponderAsLeituras()
    {
        Agenda.ListarFaltasVigentesAsync(default!, default).ReturnsForAnyArgs(Array.Empty<FaltaVigente>());
        Guid processoId = Julgamento.ProcessoSeletivoId;
        Processos.ObterVersaoVigenteAsync(processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(VersaoRegente);
        Processos.ObterVersaoDoProcessoAsync(processoId, VersaoRegente.Id, Arg.Any<CancellationToken>()).Returns(VersaoRegente);
        Julgamentos.ObterAsync(processoId, BancaId, Julgamento.Id, Arg.Any<CancellationToken>()).Returns(Julgamento);
        Julgamentos.ObterDaBancaSemResultadoAsync(processoId, BancaId, Julgamento.Id, Arg.Any<CancellationToken>()).Returns(Julgamento);
        Julgamentos.ListarEncaminhadosABancaAsync(processoId, BancaId, Arg.Any<CancellationToken>()).Returns([Julgamento]);
        Prazos.ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_prazoDasDecisoes);
        Composicoes.ObterDaBancaAsync(BancaId, Arg.Any<CancellationToken>()).Returns(_ => Banca.Composicao);
        Motivos.ListarDaVersaoPublicadaAsync(processoId, VersaoRegente.NumeroVersao, Arg.Any<CancellationToken>()).Returns([]);
        Reexames.ContarPorConcluirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_porConcluir);
        ResponderPelasDesignacoes();
        ResponderPelaInscricao();
    }

    private void ResponderPelasDesignacoes()
    {
        Designacoes.ObterDaBancaAsync(Arg.Any<Guid>(), BancaId, Arg.Any<CancellationToken>())
            .Returns(pedido => Banca.Composicao.Designacoes.SingleOrDefault(designacao => designacao.Id == pedido.ArgAt<Guid>(0)));
        Designacoes.ObterEmExercicioAsync(BancaId, Arg.Any<PessoaDaBanca>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(pedido => Banca.Composicao.Designacoes.SingleOrDefault(
                designacao => designacao.Pessoa.ContaId == pedido.Arg<PessoaDaBanca>().ContaId));
        Designacoes.ListarEmExercicioAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.Contains(BancaId)), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => Banca.Composicao.Designacoes);
    }
}

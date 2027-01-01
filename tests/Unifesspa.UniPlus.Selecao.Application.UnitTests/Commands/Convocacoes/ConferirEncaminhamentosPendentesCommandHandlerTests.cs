namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ConferirEncaminhamentosPendentesCommandHandlerTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly BancaDaEtapa _dePpi;
    private readonly BancaDaEtapa _dePcd;

    public ConferirEncaminhamentosPendentesCommandHandlerTests()
    {
        _dePpi = _cenario.Banca("ppi", TipoDeBanca.Entrevista, Ppi);
        _dePcd = _cenario.Banca("pcd", TipoDeBanca.Entrevista, Pcd);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _dePpi, _dePcd));
        _convocacoes.DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    [Fact(DisplayName = "Quem espera banca não ocupa a página: a posição passa por ele, e quem já tem banca pronta é pedido")]
    public async Task Handle_PaginaCheiaDeQuemEspera_SegueParaOsDemais()
    {
        _cenario.SemComposicao(_dePcd);
        ConvocacaoView[] esperam = [Enviada(Pcd), Enviada(Pcd)];
        ConvocacaoView pronta = Enviada(Ppi);

        (PaginaDeEnviosConferida primeira, IEnumerable<object> daPrimeira) = await ConferirAsync(null);
        (PaginaDeEnviosConferida segunda, IEnumerable<object> daSegunda) = await ConferirAsync(primeira.UltimaConvocacaoId);

        daPrimeira.Should().BeEmpty();
        primeira.UltimaConvocacaoId.Should().Be(esperam[1].Id);
        daSegunda.Should().Equal(Pedido(pronta));
        segunda.UltimaConvocacaoId.Should().BeNull();
    }

    [Fact(DisplayName = "A banca que fica pronta depois passa a receber quem esperava, e quem já foi não é pedido de novo")]
    public async Task Handle_BancaProntaDepois_PedeSoQuemEspera()
    {
        _cenario.SemComposicao(_dePcd);
        ConvocacaoView espera = Enviada(Pcd);
        await _cenario.EncaminharAsync(Enviada(Ppi));
        (await ConferirAsync(null)).Mensagens.Should().BeEmpty();

        _cenario.ComComposicao(_dePcd);

        (await ConferirAsync(null)).Mensagens.Should().Equal(Pedido(espera));
    }

    [Fact(DisplayName = "Quem espera a indicação da unidade não é pedido, e passa a ser quando a unidade define o modo automático")]
    public async Task Handle_ModoManual_SoPedeDepoisDoAutomatico()
    {
        _cenario.NoManual(_dePpi);
        ConvocacaoView espera = Enviada(Ppi);
        (await ConferirAsync(null)).Mensagens.Should().BeEmpty();

        _cenario.NoAutomatico(_dePpi);

        (await ConferirAsync(null)).Mensagens.Should().Equal(Pedido(espera));
    }

    [Fact(DisplayName = "Enquanto outra réplica confere, esta termina sem pedir nada")]
    public async Task Handle_ConferenciaOcupada_Termina()
    {
        Enviada(Ppi);
        _cenario.Encaminhamentos.ConferenciaOcupada = true;

        (PaginaDeEnviosConferida pagina, IEnumerable<object> mensagens) = await ConferirAsync(null);

        pagina.UltimaConvocacaoId.Should().BeNull();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DuasConvocacoesEsperamEntrevista_PedeUmaVezNaPagina()
    {
        CenarioDoEncaminhamento cenario = new();
        PrepararEntrevista(cenario);
        ConvocacaoView primeira = Registrar(cenario, Ppi);
        Registrar(cenario, Ppi);
        (PaginaDeEnviosConferida _, IEnumerable<object> mensagens) = await ConferirEncaminhamentosPendentesCommandHandler.Handle(
            new(null), cenario.Encaminhamentos, _convocacoes, cenario.Servico(), Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = 10 }),
            NullLogger.Instance, CancellationToken.None);
        mensagens.Should().Equal(new EncaminharConvocacaoAsBancas(cenario.ProcessoId, primeira.InscricaoId, primeira.Id));
    }

    [Fact]
    public async Task Handle_AnaliseComVideoEPresencial_SoPedeSeHouverBancaPronta()
    {
        CenarioDoEncaminhamento cenario = new();
        BancaDaEtapa video = cenario.Banca("video", TipoDeBanca.Entrevista, Ppi);
        BancaDaEtapa presencial = cenario.Banca("presencial", TipoDeBanca.Entrevista, Ppi);
        DeclararSessoes(video, presencial);
        cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, video, presencial));
        cenario.SemComposicao(video, presencial);
        Registrar(cenario, Ppi);
        (PaginaDeEnviosConferida _, IEnumerable<object> mensagens) = await ConferirEncaminhamentosPendentesCommandHandler.Handle(
            new(null), cenario.Encaminhamentos, _convocacoes, cenario.Servico(), Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = 10 }),
            NullLogger.Instance, CancellationToken.None);
        mensagens.Should().BeEmpty();
    }

    private static void DeclararSessoes(BancaDaEtapa video, BancaDaEtapa presencial)
    {
        SessaoDaBanca porVideo = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        SessaoDaBanca naSala = SessaoDaBanca.Criar("PRESENCIAL", "Sala", null, "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        video.DeclararSessaoELiberacao(porVideo, null);
        presencial.DeclararSessaoELiberacao(naSala, null);
    }

    private static void PrepararEntrevista(CenarioDoEncaminhamento cenario)
    {
        BancaDaEtapa banca = cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        SessaoDaBanca sessao = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        banca.DeclararSessaoELiberacao(sessao, null);
        cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, banca));
    }

    private ConvocacaoView Registrar(CenarioDoEncaminhamento cenario, string modalidade)
    {
        ConvocacaoView convocacao = cenario.QueEnviou(modalidade);
        _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([convocacao]);
        cenario.Encaminhamentos.Envios.Add(new(cenario.ProcessoId, convocacao.InscricaoId, convocacao.Id));
        return convocacao;
    }

    [Fact(DisplayName = "A convocação que não se consegue apurar e a que não existe mais não impedem as outras")]
    public async Task Handle_ConvocacaoSemApuracao_SegueParaAsOutras()
    {
        ConvocacaoView semVersao = _cenario.QueEnviou(Ppi) with { VersaoConfiguracaoId = Guid.CreateVersion7() };
        Registrar(semVersao);
        ConvocacaoView pronta = Enviada(Ppi);
        _cenario.Encaminhamentos.Envios.Add(new(_cenario.ProcessoId, Guid.CreateVersion7(), Guid.CreateVersion7()));

        (await ConferirAsync(null, pagina: 10)).Mensagens.Should().Equal(Pedido(pronta));
    }

    [Fact]
    public async Task Handle_FalhaNaConferenciaDaEntrevista_RegistrosEMensagensNaoContemAModalidade()
    {
        CenarioDoEncaminhamento cenario = new();
        PrepararEntrevista(cenario);
        ConvocacaoView pessoa = cenario.QueEnviou(Ppi) with { VersaoConfiguracaoId = Guid.CreateVersion7() };
        _convocacoes.DaInscricaoAsync(pessoa.InscricaoId, Arg.Any<CancellationToken>()).Returns([pessoa]);
        cenario.Encaminhamentos.Envios.Add(new(cenario.ProcessoId, pessoa.InscricaoId, pessoa.Id));
        LoggerCapturadoDeTeste<ConferirEncaminhamentosPendentesCommand> log = new();
        (PaginaDeEnviosConferida _, IEnumerable<object> mensagens) = await ConferirEncaminhamentosPendentesCommandHandler.Handle(
            new(null), cenario.Encaminhamentos, _convocacoes, cenario.Servico(), Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = 10 }),
            log, CancellationToken.None);
        log.Registros.Should().ContainSingle();
        log.Registros[0].Excecao.Should().NotBeNullOrEmpty();
        mensagens.Should().BeEmpty();
        string conteudo = JsonSerializer.Serialize(log.Registros) + JsonSerializer.Serialize(mensagens);
        conteudo.Should().NotContain(pessoa.GrupoDeVagasDeOrigem.ModalidadeCodigo)
            .And.NotContain(pessoa.GrupoDeVagasDeOrigem.ModalidadeNome);
    }

    private ConvocacaoView Enviada(string modalidade) => Registrar(_cenario.QueEnviou(modalidade));

    private ConvocacaoView Registrar(ConvocacaoView convocacao)
    {
        _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([convocacao]);
        _cenario.Encaminhamentos.Envios.Add(new(_cenario.ProcessoId, convocacao.InscricaoId, convocacao.Id));
        return convocacao;
    }

    private EncaminharConvocacaoAsBancas Pedido(ConvocacaoView convocacao) => new(_cenario.ProcessoId, convocacao.InscricaoId, convocacao.Id);

    private Task<(PaginaDeEnviosConferida Resposta, IEnumerable<object> Mensagens)> ConferirAsync(Guid? depoisDe, int pagina = 2) =>
        ConferirEncaminhamentosPendentesCommandHandler.Handle(new(depoisDe), _cenario.Encaminhamentos, _convocacoes, _cenario.Servico(),
            Options.Create(new EncaminhamentoAsBancasOptions { TamanhoDaPagina = pagina }),
            NullLogger.Instance, CancellationToken.None);
}

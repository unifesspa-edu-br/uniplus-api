namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros.AtribuirCadastrosCommandHandlerTests;

/// <summary>As recusas que dependem do conteúdo do pedido, da pessoa escolhida e dos cadastros.</summary>
public sealed class RecusasDaAtribuicaoDeCadastrosTests
{
    private static readonly (string? Campo, string Codigo)[] SequenciaDoContrato =
    [
        ("avaliacaoIds[3]", AvaliacaoDaConvocacaoErrorCodes.Repetida),
        ("justificativa", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida),
        (null, AtoDaBancaErrorCodes.ConfiguracaoMudou),
        ("designacaoId", AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel),
        ("designacaoId", ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso),
        ("avaliacaoIds[2]", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada),
        ("avaliacaoIds[4]", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada),
        ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou),
        ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento),
        ("avaliacaoIds[0]", AvaliacaoDaConvocacaoErrorCodes.JaAtribuida),
        (null, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido),
    ];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ListaAusenteOuVazia_Recusa(bool ausente)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(ausente ? null : []), ("avaliacaoIds", AvaliacaoDaConvocacaoErrorCodes.NenhumaInformada));
    }

    [Fact]
    public async Task Handle_CemCadastros_AtribuiTodos()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();

        (await cenario.AtribuirAsync(Cadastros(cenario, 100))).Value!.Atribuicoes.Should().HaveCount(100);
    }

    [Fact]
    public async Task Handle_CentoEUmCadastros_RecusaSemConsultarNemBloquearOsCadastros()
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 1));

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(Cadastros(cenario, 101)),
            ("avaliacaoIds", AvaliacaoDaConvocacaoErrorCodes.QuantidadeAcimaDoLimite));

        await cenario.Avaliacoes.DidNotReceive().TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CadastroRepetido_RecusaCadaRepeticaoNaPosicaoDela()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        Guid primeiro = cenario.NovoCadastro().Id;
        Guid segundo = cenario.NovoCadastro().Id;

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(primeiro, segundo, primeiro, primeiro),
            ("avaliacaoIds[2]", AvaliacaoDaConvocacaoErrorCodes.Repetida), ("avaliacaoIds[3]", AvaliacaoDaConvocacaoErrorCodes.Repetida));
    }

    [Fact]
    public async Task Handle_SemDesignacaoDeDestino_RecusaSemConferirNemBloquearODestino()
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 1)) { DesignacaoId = null };

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(Cadastros(cenario, 2)), ("designacaoId", CodigosDeValidacao.Obrigatorio));

        await cenario.Designacoes.DidNotReceiveWithAnyArgs().TravarAsync(default, default, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("texto com \0 caractere nulo")]
    public async Task Handle_JustificativaAusenteOuInvalida_RecusaSemCifrar(string? texto) => await ConferirJustificativaInvalidaAsync(texto);

    [Fact]
    public async Task Handle_JustificativaDe501Caracteres_RecusaSemCifrar() => await ConferirJustificativaInvalidaAsync(new string('a', 501));

    [Fact]
    public async Task Handle_JustificativaDe500Caracteres_Atribui()
    {
        CenarioDaAtribuicaoDeTeste cenario = new() { TextoDaJustificativa = new string('a', 500) };
        cenario.Cifrador.CifrarAsync(default!, default).ReturnsForAnyArgs(CenarioDaAtribuicaoDeTeste.Cifrada);

        (await cenario.AtribuirAsync(cenario.NovoCadastro().Id)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_DesignacaoForaDeExercicioOuComOutraDaMesmaPessoa_Recusa(bool comOutraEmExercicio)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        cenario.RetirarODestinoDoExercicio(comOutraEmExercicio ? cenario.Designacao("avaliadora") : null);

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cenario.NovoCadastro().Id),
            ("designacaoId", AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel));
    }

    [Fact]
    public async Task Handle_DesignacaoInexistenteOuDeOutraBanca_RecusaSemConferirOQueDependeDela()
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 1)) { DesignacaoId = Guid.CreateVersion7() };

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(Cadastros(cenario, 2)),
            ("designacaoId", AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel));

        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TemInscricaoEnviadaAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_DestinoComInscricaoEnviada_Recusa()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        cenario.InscreverODestino();

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cenario.NovoCadastro().Id),
            ("designacaoId", ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso));
    }

    [Fact]
    public async Task Handle_UmCadastroInexistente_RecusaOPedidoInteiroNaPosicaoDele()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        AvaliacaoDaConvocacao existente = cenario.NovoCadastro();

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(existente.Id, Guid.CreateVersion7()),
            ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada));

        existente.AtribuicaoVigenteId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_BancaQueNaVersaoDaChamadaDecidePorVotacao_RecusaComoNaoEncontrado()
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista));

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cenario.NovoCadastro().Id),
            ("avaliacaoIds[0]", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_UmaDasChamadasComOEnvioEmAndamento_RecusaOPedidoInteiroNaPosicaoDele(bool comDestino)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        if (!comDestino) cenario.DesignacaoId = null;
        AvaliacaoDaConvocacao encerrada = cenario.NovoCadastro();
        AvaliacaoDaConvocacao emAndamento = cenario.NovoCadastro(fimDoEnvio: CenarioDaAtribuicaoDeTeste.Instante.AddDays(3));

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(encerrada.Id, emAndamento.Id);

        (string? Campo, string Codigo) recusa = ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        await ConferirSemGravarAsync(cenario, resultado, comDestino ? [recusa] : [("designacaoId", CodigosDeValidacao.Obrigatorio), recusa]);
        encerrada.AtribuicaoVigenteId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_CadastroJaComAPessoaEscolhida_RecusaNaPosicaoDele()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        Guid livre = cenario.NovoCadastro().Id;

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(livre, cenario.NovoCadastro(cenario.Destino).Id);

        await ConferirSemGravarAsync(cenario, resultado, ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.JaAtribuida));
        resultado.Error!.Message.Should().Be("Este cadastro já está com a pessoa escolhida.");
    }

    [Theory]
    [InlineData(5, 3, false)]
    [InlineData(5, 4, true)]
    [InlineData(null, 400, false)]
    public async Task Handle_DoisCadastros_SomaOsQueAPessoaJaTemAoConferirOLimite(int? limite, int emAnalise, bool recusa)
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite));
        cenario.ComCadastrosEmAnalise(emAnalise);

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(Cadastros(cenario, 2));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            recusa ? [((string?)null, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido)] : []);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(null, false)]
    public async Task Handle_ChamadasDeVersoesDiferentes_ValeOMenorLimite(int? limiteDaOutraVersao, bool recusa)
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 9));
        Guid daOutraVersao = cenario.NovoCadastro(versao: cenario.OutraVersaoComLimite(limiteDaOutraVersao)).Id;

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(cenario.NovoCadastro().Id, daOutraVersao);

        resultado.IsFailure.Should().Be(recusa);
        if (recusa) resultado.Error!.Message.Should().Be("Esta atribuição passa do limite de 1 cadastro em análise por pessoa nesta banca.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CadastroJaComParecer_RecusaNaPosicaoDeleComOuSemDestino(bool comDestino)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        if (!comDestino) cenario.DesignacaoId = null;
        DesignacaoNaBanca quemConcluiu = cenario.Designacao("outra");
        AvaliacaoDaConvocacao concluido = cenario.NovoCadastro(quemConcluiu);
        ParecerDaBancaDeTeste.Concluir(concluido, quemConcluiu, CenarioDaAtribuicaoDeTeste.Instante);

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(cenario.NovoCadastro().Id, concluido.Id);

        (string? Campo, string Codigo) jaConcluida = ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.JaConcluida);
        await ConferirSemGravarAsync(cenario, resultado,
            comDestino ? [jaConcluida] : [("designacaoId", CodigosDeValidacao.Obrigatorio), jaConcluida]);
    }

    [Fact]
    public async Task Handle_TodasAsRecusasQueOcorremJuntas_DevolveASequenciaCompletaDoContratoComAsPosicoes()
    {
        CenarioDaAtribuicaoDeTeste cenario = CenarioComTudoRecusado();
        Guid comODestino = cenario.NovoCadastro(cenario.Destino).Id;
        AvaliacaoDaConvocacao mudou = cenario.NovoCadastro(fimDoEnvio: CenarioDaAtribuicaoDeTeste.Instante);
        cenario.MudarDuranteAEspera(mudou, cenario.Designacao("outra"));

        Guid[] pedidos = [comODestino, mudou.Id, Guid.CreateVersion7(), comODestino, Guid.CreateVersion7()];

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(pedidos), SequenciaDoContrato);
    }

    [Fact]
    public async Task Handle_ListaAcimaDoMaximoComOsDemaisCamposAusentes_DevolveTodasAsRecusasDoPedidoEDaVersao()
    {
        CenarioDaAtribuicaoDeTeste cenario = new() { DesignacaoId = null, TextoDaJustificativa = null };
        cenario.EntrarEmVigorOutraVersao();
        Guid[] cadastros = Cadastros(cenario, 100);

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync([.. cadastros, cadastros[0]]),
            ("avaliacaoIds", AvaliacaoDaConvocacaoErrorCodes.QuantidadeAcimaDoLimite),
            ("avaliacaoIds[100]", AvaliacaoDaConvocacaoErrorCodes.Repetida),
            ("designacaoId", CodigosDeValidacao.Obrigatorio),
            ("justificativa", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida),
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
    }

    [Fact]
    public void ToString_DoComando_NaoMostraAJustificativa()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();

        new AtribuirCadastrosCommand(cenario.ProcessoId, cenario.Ato, [], cenario.DesignacaoId, CenarioDaAtribuicaoDeTeste.Justificativa)
            .ToString().Should().Be(nameof(AtribuirCadastrosCommand));
    }

    private static CenarioDaAtribuicaoDeTeste CenarioComTudoRecusado()
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 1)) { TextoDaJustificativa = " " };
        cenario.EntrarEmVigorOutraVersao();
        cenario.RetirarODestinoDoExercicio();
        cenario.InscreverODestino();
        cenario.ComCadastrosEmAnalise(1);
        return cenario;
    }

    private static async Task ConferirJustificativaInvalidaAsync(string? texto)
    {
        CenarioDaAtribuicaoDeTeste cenario = new() { TextoDaJustificativa = texto };

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(cenario.NovoCadastro().Id);

        await ConferirSemGravarAsync(cenario, resultado, ("justificativa", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida));
        resultado.Error!.Message.Should().Be("Informe a justificativa, com no máximo 500 caracteres.");
        await cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    private static Guid[] Cadastros(CenarioDaAtribuicaoDeTeste cenario, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(_ => cenario.NovoCadastro().Id)];
}

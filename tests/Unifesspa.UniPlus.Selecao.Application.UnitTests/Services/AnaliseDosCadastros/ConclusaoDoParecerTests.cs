namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A ordem do registro do parecer: preparar o conteúdo, tomar as travas, conferir o estado e gravar.</summary>
public sealed class ConclusaoDoParecerTests
{
    [Fact]
    public async Task Concluir_CadastroJaConcluido_ComparaECifraOConteudoAntesDeTomarAsTravas()
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();
        cenario.Cifrador.ClearReceivedCalls();
        List<string> ordem = [];
        cenario.Cifrador.When(cifrador => cifrador.DecifrarAsync(Arg.Any<ParecerDaBanca>(), Arg.Any<CancellationToken>())).Do(_ => ordem.Add("decifra"));
        cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>())).Do(_ => ordem.Add("cifra"));
        cenario.Avaliacoes.When(avaliacoes => avaliacoes.TravarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())).Do(_ => ordem.Add("trava"));

        Result<ParecerRegistradoDto> resultado = await cenario.ConcluirAsync(cenario.Aceite("Outro texto."));

        resultado.Value!.Numero.Should().Be(2);
        ordem.Should().Equal("decifra", "cifra", "trava");
    }

    [Fact(DisplayName = "O parecer trava o processo antes de conferir se o resultado da chamada já saiu e antes de gravar")]
    public async Task Concluir_TravaOProcessoAntesDeConferirAPublicacaoEDeGravar()
    {
        CenarioDoParecerDeTeste cenario = new();
        Guid processo = cenario.Encaminhamento.ProcessoSeletivoId;

        (await cenario.ConcluirAsync()).IsSuccess.Should().BeTrue();

        Received.InOrder(() =>
        {
            _ = cenario.Processos.TravarParaLeituraAsync(processo, Arg.Any<CancellationToken>());
            _ = cenario.Atos.ListarDoProcessoAsync(processo, Arg.Any<CancellationToken>());
            cenario.Avaliacoes.AdicionarParecer(Arg.Any<ParecerDaBanca>());
            _ = cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Concluir_EnvioLidoSemDocumentoADecidir_TambemFicaNoParecer()
    {
        CenarioDoParecerDeTeste cenario = new();
        ParecerDaBanca? gravado = null;
        cenario.Avaliacoes.When(avaliacoes => avaliacoes.AdicionarParecer(Arg.Any<ParecerDaBanca>()))
            .Do(chamada => gravado = chamada.Arg<ParecerDaBanca>());

        (await cenario.ConcluirAsync()).IsSuccess.Should().BeTrue();

        gravado!.Itens.Should().ContainSingle().Which.ComprovanteId.Should().Be(cenario.ComprovanteId);
        gravado.ComprovantesConferidos.Should().BeEquivalentTo(cenario.ComprovantesLidos).And.HaveCount(2);
    }

    [Fact]
    public async Task Concluir_EstadoEConteudoRecusados_RespondeSoAsRecusasDoEstado()
    {
        CenarioDoParecerDeTeste cenario = CenarioDoParecerDeTeste.ComTudoRecusado();
        cenario.RegistrarAFalta();

        Codigos(await cenario.ConcluirAsync(Invalido(cenario))).Should().Equal(
            AtoDaBancaErrorCodes.ConfiguracaoMudou, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento, AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce,
            InscricaoErrorCodes.InscricaoCancelada, AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada);
    }

    [Fact]
    public async Task Concluir_PessoaComFalta_RecusaSemGravar()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.RegistrarAFalta();

        Codigos(await cenario.ConcluirAsync()).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada);

        await ConferirQueNadaSeGravouAsync(cenario);
    }

    [Fact]
    public async Task Concluir_InscricaoCanceladaDuranteOPreparo_RecusaSemGravar()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(_ => cenario.CancelarAInscricao());

        Codigos(await cenario.ConcluirAsync()).Should().Equal(InscricaoErrorCodes.InscricaoCancelada);

        await ConferirQueNadaSeGravouAsync(cenario);
    }

    [Fact]
    public async Task Concluir_SoOConteudoRecusado_RespondeTodasAsRecusasDeleSemCifrar()
    {
        CenarioDoParecerDeTeste cenario = new();

        Codigos(await cenario.ConcluirAsync(Invalido(cenario))).Should().Equal(
            ParecerDaBancaErrorCodes.ItemSemDecisao, ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica);

        await cenario.Cifrador.DidNotReceive().CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>());
        await ConferirQueNadaSeGravouAsync(cenario);
    }

    [Fact]
    public async Task Concluir_DocumentosNaoLidos_NaoCifraERecusaPelaVersaoDoCadastro()
    {
        CenarioDoParecerDeTeste cenario = new();

        Codigos(await cenario.ConcluirAsync(comDocumentos: false)).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);

        await cenario.Cifrador.DidNotReceive().CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Concluir_EnvioOuCadastroMudaDuranteOPreparo_RecusaPelaVersaoSemGravar(bool envio)
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>())).Do(_ =>
        {
            if (envio) cenario.ReceberEnvio();
            else cenario.Avaliacoes.ObterVersaoDaLinha(cenario.Avaliacao).Returns(CenarioDoParecerDeTeste.VersaoDaLinha + 1);
        });

        Codigos(await cenario.ConcluirAsync()).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);

        await ConferirQueNadaSeGravouAsync(cenario);
    }

    [Theory(DisplayName = "Com a lista escolhida pela unidade, o parecer só é recusado quando chega envio depois da leitura")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Concluir_ComListaDaUnidade_SoRecusaQuandoChegaEnvio(bool envio)
    {
        CenarioDoParecerDeTeste cenario = new() { EscolhaDaListaId = Guid.CreateVersion7() };
        cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>())).Do(_ =>
        {
            if (envio) cenario.ReceberEnvio();
        });

        Result<ParecerRegistradoDto> resultado = await cenario.ConcluirAsync();

        Codigos(resultado).Should().Equal(envio ? [AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou] : []);
        cenario.Avaliacoes.Received(envio ? 0 : 1).AdicionarParecer(Arg.Any<ParecerDaBanca>());
    }

    [Fact]
    public async Task Concluir_MarcacoesSalvasQueJaNaoExistem_RecusaSemGravar()
    {
        CenarioDoParecerDeTeste cenario = new();

        Codigos(await cenario.ConcluirAsync(versaoDasMarcacoes: "lida")).Should().Equal(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);

        await ConferirQueNadaSeGravouAsync(cenario);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Concluir_MesmoConteudo_SoEAceitoDepoisDaDevolucao(bool devolvido)
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();
        if (devolvido)
        {
            cenario.Avaliacao.Devolver(Guid.CreateVersion7(), new PessoaDaBanca("emissor-de-teste", "presidencia"),
                TextoSensivelCifrado.Reidratar([1]), CenarioDoParecerDeTeste.Instante).IsSuccess.Should().BeTrue();
        }

        Result<ParecerRegistradoDto> resultado = await cenario.ConcluirAsync();

        Codigos(resultado).Should().Equal(devolvido ? [] : [ParecerDaBancaErrorCodes.Repetido]);
        resultado.IsSuccess.Should().Be(devolvido);
    }

    [Fact]
    public async Task Concluir_MesmoConteudoComEnvioNovoLido_AceitaSemDecifrarOAnterior()
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();
        Guid anterior = cenario.Avaliacao.ParecerVigenteId!.Value;
        cenario.ReenviarSoRespostas();

        Result<ParecerRegistradoDto> resultado = await cenario.ConcluirAsync();

        resultado.IsSuccess.Should().BeTrue();
        cenario.Avaliacao.ParecerVigenteId.Should().NotBeNull().And.NotBe(anterior);
        await cenario.Cifrador.DidNotReceive().DecifrarAsync(Arg.Any<ParecerDaBanca>(), Arg.Any<CancellationToken>());
    }

    private static ParecerInformado Invalido(CenarioDoParecerDeTeste cenario) =>
        cenario.Aceite() with { Itens = [], Marcacoes = [new("item_inexistente", "ATENDIDO")] };

    private static async Task ConferirQueNadaSeGravouAsync(CenarioDoParecerDeTeste cenario)
    {
        cenario.Avaliacoes.DidNotReceive().AdicionarParecer(Arg.Any<ParecerDaBanca>());
        await cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(static recusa => recusa.Error.Code);
}

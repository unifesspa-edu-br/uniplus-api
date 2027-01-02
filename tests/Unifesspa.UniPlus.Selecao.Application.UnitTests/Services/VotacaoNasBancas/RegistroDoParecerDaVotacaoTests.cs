namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegistroDoParecerDaVotacaoTests
{
    [Fact]
    public async Task Registrar_VotacaoDecidida_ConcluiOCadastroComOParecer()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await DecididoAsync();

        ParecerDaVotacaoRegistradoDto parecer = (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).Value!;

        caso.Cadastro.Avaliacao.ParecerVigenteId.Should().Be(parecer.ParecerId);
        parecer.NumeroDaVotacao.Should().Be(1);
        parecer.ETag.Should().NotBeNullOrEmpty();
        caso.Cenario.Avaliacoes.Received(1).AdicionarParecer(Arg.Is<ParecerDaBanca>(gravado => gravado.Id == parecer.ParecerId));
    }

    [Fact(DisplayName = "O parecer da votação trava o processo antes de conferir se o resultado da chamada já saiu e antes de gravar")]
    public async Task Registrar_TravaOProcessoAntesDeConferirAPublicacaoEDeGravar()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await DecididoAsync();
        EsquecerAsChamadasAnteriores(caso.Cenario);

        (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).IsSuccess.Should().BeTrue();

        ConferirATravaAntesDaPublicacaoEDaGravacao(caso.Cenario);
    }

    private static void EsquecerAsChamadasAnteriores(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Processo.Processos.ClearReceivedCalls();
        cenario.AtosDoProcesso.ClearReceivedCalls();
        cenario.Avaliacoes.ClearReceivedCalls();
        cenario.Atos.Unidade.ClearReceivedCalls();
    }

    private static void ConferirATravaAntesDaPublicacaoEDaGravacao(CenarioDaConsultaDosCadastros cenario) => Received.InOrder(() =>
    {
        Guid processo = cenario.Processo.ProcessoId;
        _ = cenario.Processo.Processos.TravarParaLeituraAsync(processo, Arg.Any<CancellationToken>());
        _ = cenario.AtosDoProcesso.ListarDoProcessoAsync(processo, Arg.Any<CancellationToken>());
        cenario.Avaliacoes.AdicionarParecer(Arg.Any<ParecerDaBanca>());
        _ = cenario.Atos.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    });

    [Fact]
    public async Task Registrar_OMesmoParecerDeNovo_RecusaARepeticao()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await ComParecerAsync();

        Codigos(await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).Should().Equal(ParecerDaBancaErrorCodes.Repetido);
    }

    // Com o cadastro em outra versão, a comparação com o que vale não se responde.
    [Fact]
    public async Task Registrar_OMesmoParecerComAVersaoAntiga_RecusaSoAVersao()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await ComParecerAsync();

        Codigos(await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo, precondicao: VersaoAntiga()))
            .Should().Equal(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou().Code);
    }

    [Fact]
    public async Task Registrar_VotacaoAindaAberta_RecusaSemCifrar()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        Guid motivo = Motivo(caso);

        Codigos(await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).Should().Equal(VotacaoDaBancaErrorCodes.EmCurso);

        await caso.Cenario.Cifrador.DidNotReceive().CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_MotivoDeFora_SemFundamentacaoEComVersaoAntiga_RespondeTodas()
    {
        (CenarioDeVotacaoDeTeste caso, _) = await DecididoAsync();

        Result<ParecerDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.RegistrarParecerAsync(
            caso.Cadastro, Guid.CreateVersion7(), fundamentacao: null, precondicao: VersaoAntiga());

        Codigos(resultado).Should().HaveCount(3).And.Contain(ParecerDaBancaErrorCodes.MotivoInvalido)
            .And.HaveElementAt(2, AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou().Code);
        caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarParecer(default!);
    }

    [Fact]
    public async Task Registrar_MotivoDeOutroSentido_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync("FAVORAVEL");
        Guid motivo = Motivo(caso);
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        Codigos(await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).Should().Equal(ParecerDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact(DisplayName = "O parecer da votação que usa o motivo de falta de envio é recusado e não é gravado")]
    public async Task Registrar_MotivoDeFaltaDeEnvio_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync("DESFAVORAVEL");
        Guid motivo = Motivo(caso, "SEM_ENVIO");
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        Codigos(await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).Should().Equal(ParecerDaBancaErrorCodes.MotivoInvalido);
        caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarParecer(default!);
    }

    [Fact]
    public async Task Registrar_SemPermissaoDeConduzir_RespondeNaoEncontrado()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);

        (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, Guid.CreateVersion7()))
            .Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }

    [Fact]
    public async Task Registrar_DesignacaoEncerradaEnquantoEsperava_RecusaSozinha()
    {
        (CenarioDeVotacaoDeTeste caso, _) = await DecididoAsync();
        caso.Cenario.Atos.Unidade.ClearReceivedCalls();
        caso.EncerrarADesignacaoDuranteAEspera();

        Result<ParecerDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.RegistrarParecerAsync(
            caso.Cadastro, Guid.CreateVersion7(), fundamentacao: null, precondicao: VersaoAntiga());

        Codigos(resultado).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarParecer(default!);
        await caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    internal static async Task<(CenarioDeVotacaoDeTeste Caso, Guid MotivoId)> DecididoAsync()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();
        Guid motivo = Motivo(caso);
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);
        return (caso, motivo);
    }

    /// <summary>O parecer já registrado, que passa a ser o último e o que vale.</summary>
    internal static async Task<(CenarioDeVotacaoDeTeste Caso, Guid MotivoId)> ComParecerAsync()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await DecididoAsync();
        ParecerEmClaro? cifrado = null;
        ParecerDaBanca? gravado = null;
        caso.Cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(chamada => cifrado ??= chamada.Arg<ParecerEmClaro>());
        caso.Cenario.Avaliacoes.When(repositorio => repositorio.AdicionarParecer(Arg.Any<ParecerDaBanca>()))
            .Do(chamada => gravado = chamada.Arg<ParecerDaBanca>());
        (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo)).IsSuccess.Should().BeTrue();
        caso.Cenario.Avaliacoes.ObterUltimoParecerAsync(caso.Cadastro.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(gravado);
        caso.Cenario.Cifrador.DecifrarAsync(gravado!, Arg.Any<CancellationToken>()).Returns(cifrado!);
        return (caso, motivo);
    }

    /// <summary>Um motivo desfavorável do edital para a banca, devolvido pelo identificador que o pedido informa.</summary>
    internal static Guid Motivo(CenarioDeVotacaoDeTeste caso, string? subclassificacao = null)
    {
        MotivoDeDecisaoDoProcesso motivo = caso.Cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "M1", subclassificacao: subclassificacao);
        caso.Cenario.Motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs([motivo]);
        return motivo.MotivoDeDecisaoOrigemId;
    }

    private static PrecondicaoIfMatch VersaoAntiga() => PrecondicaoIfMatch.DeTags(["\"outra\""]);

    private static IEnumerable<string> Codigos(Result<ParecerDaVotacaoRegistradoDto> resultado) =>
        resultado.Errors.Select(static recusa => recusa.Error.Code);
}

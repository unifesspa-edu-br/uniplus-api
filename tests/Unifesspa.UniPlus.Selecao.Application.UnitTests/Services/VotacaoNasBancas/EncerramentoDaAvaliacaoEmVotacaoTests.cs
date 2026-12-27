namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

public sealed class EncerramentoDaAvaliacaoEmVotacaoTests
{
    [Fact]
    public async Task Encerrar_ComMaioria_GravaAVotacaoSemAbrirOutra()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        EncerramentoDaVotacaoDto encerrada = (await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Value!;

        (encerrada.NumeroDaVotacao, encerrada.NovaVotacao).Should().Be((1, null));
        await caso.Cenario.Votacoes.Received(1).AdicionarAsync(
            Arg.Is<VotacaoDaAvaliacao>(votacao => votacao.Id == encerrada.VotacaoId), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("FAVORAVEL")]
    [InlineData("DESFAVORAVEL")]
    public async Task Encerrar_DoisVotosSemAPresidencia_RecusaSejamIguaisOuDivididos(string daVice)
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().SemOVotoDaPresidenciaAsync(daVice);

        Codigos(await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Should().Equal(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar);
    }

    [Fact]
    public async Task Encerrar_ComUmVotoSo_RecusaPorFaltaremVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        Codigos(await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
    }

    [Fact]
    public async Task Encerrar_NumeroErradoEInscricaoCancelada_RespondeAsDuas()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;

        Codigos(await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro, numero: 2)).Should().Equal(
            "Inscricao.InscricaoCancelada", VotacaoDaBancaErrorCodes.NumeroEncerrado);
    }

    [Fact]
    public async Task Encerrar_SemUmTitularDesignado_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.Atos.RetirarDaBanca(caso.Cenario.Atos.Vice);

        Codigos(await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Should().Equal(
            VotacaoDaBancaErrorCodes.DesignacaoIncompleta, VotacaoDaBancaErrorCodes.FaltamVotos);
    }

    [Fact]
    public async Task Encerrar_SemPermissaoDeConduzir_RespondeNaoEncontradoSemLerOsVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);

        (await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());

        await caso.Cenario.Votacoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default);
    }

    [Fact]
    public async Task Encerrar_DesignacaoEncerradaEnquantoEsperava_RecusaSozinha()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
        caso.Cenario.Atos.Unidade.ClearReceivedCalls();
        caso.EncerrarADesignacaoDuranteAEspera();

        Codigos(await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro, numero: 2)).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);

        await caso.Cenario.Votacoes.DidNotReceive().AdicionarAsync(Arg.Any<VotacaoDaAvaliacao>(), Arg.Any<CancellationToken>());
        await caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static IEnumerable<string> Codigos(Result<EncerramentoDaVotacaoDto> resultado) =>
        resultado.Errors.Select(static recusa => recusa.Error.Code);
}

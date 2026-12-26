namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegistroDoVotoTests
{
    [Fact]
    public async Task Votar_PrimeiroVoto_GravaEDeixaAVotacaoAberta()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();

        VotoDaVotacaoRegistradoDto voto = (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Value!;

        (voto.NumeroDaVotacao, voto.VotacaoEncerrada, voto.NovaVotacao).Should().Be((1, false, null));
        await caso.Cenario.Atos.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Votar_UltimoTitularNaVotacaoQueEncerraSozinha_InformaQueEncerrou()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            CenarioDeVotacaoDeTeste.BancaQueVota(3, "MAIORIA_SIMPLES", "VOTO_DA_PRESIDENCIA", "TODOS_OS_TITULARES"));
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Vice);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Value!.VotacaoEncerrada.Should().BeFalse();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        VotoDaVotacaoRegistradoDto ultimo = (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Value!;

        (ultimo.VotacaoEncerrada, ultimo.NovaVotacao).Should().Be((true, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Votar_SemObservacao_RecusaNoCampoDaObservacaoSemGravar(string? observacao)
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(caso.Cadastro, observacao: observacao);

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code))
            .Should().Equal(("observacao", CodigosDeValidacao.Obrigatorio));
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_SemSentidoEComOutraVersaoDoCadastro_RespondeAsDuasSemGravar()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(
            caso.Cadastro, sentido: null, precondicao: PrecondicaoIfMatch.DeTags(["\"outra\""]));

        Codigos(resultado).Should().Equal(VotacaoDaBancaErrorCodes.SentidoInvalido, AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou().Code);
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_NumeroQueNaoEstaValendo_Recusa() => await RecusaAsync(
        caso => caso.Cenario.Atos.VotarAsync(caso.Cadastro, numero: 2), VotacaoDaBancaErrorCodes.NumeroEncerrado);

    [Fact]
    public async Task Votar_SuplenteSemSubstituicao_RecusaPorNaoTerLugar() => await RecusaAsync(
        caso =>
        {
            caso.Cenario.AtuarComo(caso.Cenario.Atos.Suplente());
            return caso.Cenario.Atos.VotarAsync(caso.Cadastro);
        },
        VotacaoDaBancaErrorCodes.SemLugar);

    [Fact]
    public async Task Votar_MesmoVotoDeNovo_Recusa() => await RecusaAsync(
        async caso =>
        {
            (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
            caso.Cenario.Atos.Unidade.ClearReceivedCalls();
            return await caso.Cenario.Atos.VotarAsync(caso.Cadastro);
        },
        VotacaoDaBancaErrorCodes.VotoRepetido);

    [Fact]
    public async Task Votar_ResultadoPublicado_Recusa() => await RecusaAsync(
        caso =>
        {
            caso.Cenario.PublicarResultado(caso.Cadastro);
            return caso.Cenario.Atos.VotarAsync(caso.Cadastro);
        },
        AvaliacaoDaConvocacaoErrors.ResultadoPublicado().Code);

    [Fact]
    public async Task Votar_PeriodoDeEnvioAberto_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.ReabrirOEnvio(caso.Cadastro);

        Codigos(await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_SemEnvioNestaConvocacao_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso = caso with
        {
            Cadastro = caso.Cenario.Atos.ReceberParaVotar(caso.Cadastro.Encaminhamento.VersaoConfiguracaoId, enviado: false),
        };

        // Sem envio, a versão que a pessoa leu é só a que a consulta do cadastro informa.
        PrecondicaoIfMatch lida = PrecondicaoIfMatch.DeTags(
            [(await caso.Cenario.AbrirAsync(caso.Cadastro.Avaliacao.Id)).Value!.ETag]);

        Codigos(await caso.Cenario.Atos.VotarAsync(caso.Cadastro, precondicao: lida))
            .Should().Equal(AvaliacaoDaConvocacaoErrors.SemEnvio().Code);
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_PessoaComFalta_Recusa() => await RecusaAsync(
        caso =>
        {
            RegistrarAFalta(caso);
            return caso.Cenario.Atos.VotarAsync(caso.Cadastro);
        },
        AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada);

    [Fact(DisplayName = "As recusas saem juntas: conteúdo, situação, falta e lugar")]
    public async Task Votar_PessoaComFaltaEOutrasRecusas_DevolveASequenciaInteira()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.PublicarResultado(caso.Cadastro);
        caso.Cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;
        RegistrarAFalta(caso);
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Suplente());

        Codigos(await caso.Cenario.Atos.VotarAsync(caso.Cadastro, observacao: null)).Should().Equal(
            CodigosDeValidacao.Obrigatorio, AvaliacaoDaConvocacaoErrors.ResultadoPublicado().Code, "Inscricao.InscricaoCancelada",
            AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada, VotacaoDaBancaErrorCodes.SemLugar);
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task ConsultarVotacao_PessoaComFalta_NaoRevelaAFalta()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        RegistrarAFalta(caso);

        VotacaoDaAvaliacaoDto votacao = (await caso.Cenario.Atos.ConsultarVotacaoAsync(caso.Cadastro)).Value!;

        JsonSerializer.Serialize(votacao).Should().NotContain("falta_registrada").And.NotContain("FaltaRegistrada");
        await caso.Cenario.Agenda.DidNotReceiveWithAnyArgs().TemFaltaVigenteAsync(default, default);
    }

    private static void RegistrarAFalta(CenarioDeVotacaoDeTeste caso) =>
        caso.Cenario.Agenda.TemFaltaVigenteAsync(caso.Cadastro.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(true);

    [Fact]
    public async Task Votar_InscricaoCancelada_Recusa()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;

        Codigos(await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Should().Equal("Inscricao.InscricaoCancelada");
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_ConfiguracaoMudouDepoisDoAcesso_Recusa() => await RecusaAsync(
        caso =>
        {
            caso.Cenario.MudarAConfiguracaoDepoisDoAcesso();
            return caso.Cenario.Atos.VotarAsync(caso.Cadastro);
        },
        AtoDaBancaErrorCodes.ConfiguracaoMudou);

    [Fact]
    public async Task Votar_DesignacaoEncerradaEnquantoEsperava_RecusaSozinha()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.EncerrarADesignacaoDuranteAEspera();

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(caso.Cadastro, sentido: null);

        resultado.Error.Should().Be(AtoAutorizadoDaBanca.DesignacaoMudou);
        await NadaGravadoAsync(caso);
    }

    [Fact]
    public async Task Votar_SemPermissaoDeAvaliar_RespondeNaoEncontradoSemLerOsVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            PermissaoSelecao.AvaliacoesConduzir, PermissaoSelecao.AvaliacoesConsultar);

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(caso.Cadastro);

        resultado.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        await caso.Cenario.Votacoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default);
    }

    [Fact]
    public async Task Votar_BancaQueDecidePorAtoIndividual_RespondeNaoEncontradoSemRegistrarAcesso()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental));

        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        await caso.Cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    private static async Task RecusaAsync(
        Func<CenarioDeVotacaoDeTeste, Task<Result<VotoDaVotacaoRegistradoDto>>> votar, string codigo)
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();

        Result<VotoDaVotacaoRegistradoDto> resultado = await votar(caso);

        Codigos(resultado).Should().Equal(codigo);
        await NadaGravadoAsync(caso);
    }

    private static IEnumerable<string> Codigos(Result<VotoDaVotacaoRegistradoDto> resultado) =>
        resultado.Errors.Select(static recusa => recusa.Error.Code);

    private static Task<int> NadaGravadoAsync(CenarioDeVotacaoDeTeste caso) =>
        caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
}

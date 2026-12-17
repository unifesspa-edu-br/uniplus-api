namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A consulta da conta pelo CPF, na ordem: permissão, CPF, limite, registro de início e busca, registro final. Cada
/// recusa para onde está: nenhuma consome o que vem depois dela.
/// </summary>
public sealed class ConsultaDeContaParaDesignacaoTests
{
    [Fact]
    public async Task Consultar_ContaEncontrada_DevolveSoOsTresCamposComOCpfInformadoSoComDigitos()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().Be(new ContaParaDesignacaoDto("conta-da-pessoa", "Maria de Souza", CenarioDaConsultaDeConta.CpfSoComDigitos));
        JsonDocument.Parse(JsonSerializer.Serialize(resultado.Value)).RootElement.EnumerateObject().Select(p => p.Name)
            .Should().Equal("ContaId", "NomeParaExibicao", "Cpf");
    }

    [Fact]
    public async Task Consultar_ContaEncontrada_SegueAOrdemEGuardaOsDoisRegistros()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        await c.Consultar(c.Consulta());

        Received.InOrder(() =>
        {
            _ = c.Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
            _ = c.Limite.ReservarAsync(CenarioDaConsultaDeConta.EmissorDeQuemConsulta, CenarioDaConsultaDeConta.ContaDeQuemConsulta, Arg.Any<CancellationToken>());
            _ = c.Registro.RegistrarInicioAsync(Arg.Any<RegistroDecisaoAcesso>(), Arg.Any<CancellationToken>());
            _ = c.Contas.ObterAsync(Arg.Any<Kernel.Domain.ValueObjects.Cpf>(), Arg.Any<CancellationToken>());
            _ = c.Registro.RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.Encontrada, null, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Consultar_SemPermissaoECpfVazioELimiteExcedido_RecusaPelaPermissaoESemTocarNoQueVemDepois()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.UnidadeQueResponde = Guid.NewGuid();
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromMinutes(5)));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta(cpf: null));

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Consultar_PermitidoComCpfVazioELimiteExcedido_RecusaPeloCpfESemConsumirOLimite()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromMinutes(5)));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta(cpf: null));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("cpf");
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("111.111.111-11")]
    [InlineData("529.982.247-24")]
    [InlineData("5299822")]
    public async Task Consultar_CpfVazioOuInvalido_Recusa422ComCampoCpfESemConsumirLimiteNemBuscar(string? cpf)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta(cpf));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("cpf");
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_LimiteExcedido_LancaComOTempoQueFaltaESemBuscarNemRegistrarInicio()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90)));

        LimiteDeConsultasExcedidoException falha = await Assert.ThrowsAsync<LimiteDeConsultasExcedidoException>(() => c.Consultar(c.Consulta()));

        falha.TempoRestante.Should().Be(TimeSpan.FromSeconds(90));
        await NaoBuscouAsync(c);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_ReservaNaoConfirmada_RecusaComServicoIndisponivelESemBuscar()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ReservaNaoConfirmada());

        await Assert.ThrowsAsync<ContasIndisponiveisException>(() => c.Consultar(c.Consulta()));

        await NaoBuscouAsync(c);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_SemContaParaOCpf_RecusaComContaNaoEncontradaESemRepetirOCpf()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.Error!.Code.Should().Be(ConsultaDeContaErrorCodes.ContaNaoEncontrada);
        resultado.Error.Message.Should().Contain("Peça à pessoa que acesse o Uni+").And.NotContain("529").And.NotContain("247");
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.SemContaDisponivel, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_ProvedorIndisponivel_RegistraFalhaNaBuscaEPropagaOServicoIndisponivel()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs<Task<ContaEncontrada?>>(_ => throw new ContasIndisponiveisException());

        await Assert.ThrowsAsync<ContasIndisponiveisException>(() => c.Consultar(c.Consulta()));

        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.FalhaNaBusca, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_RegistroDeInicioNaoGravado_NaoBusca()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Registro.RegistrarInicioAsync(default!, default).ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException())));

        await Assert.ThrowsAsync<RegistroDeAcessoNaoGravadoException>(() => c.Consultar(c.Consulta()));

        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Consultar_RegistroFinalNaoGravado_NaoDevolveDadoDaConta()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.Registro.RegistrarFinalAsync(default!, default, default, default).ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException())));

        Func<Task<Result<ContaParaDesignacaoDto>>> consulta = () => c.Consultar(c.Consulta());

        await consulta.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact]
    public async Task Consultar_CadaConsulta_ReservaUmaSoVezParaAContaDeQuemConsulta()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        await c.Consultar(c.Consulta());

        await c.Limite.Received(1).ReservarAsync(
            CenarioDaConsultaDeConta.EmissorDeQuemConsulta, CenarioDaConsultaDeConta.ContaDeQuemConsulta, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Textos_ConsultaPedidoEErros_NaoRepetemOCpf()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        string[] textos =
        [
            c.Consulta().ToString(),
            new ContaParaDesignacaoDto("conta", "Maria de Souza", CenarioDaConsultaDeConta.CpfSoComDigitos).ToString(),
            ConsultaDeContaErrors.ContaNaoEncontrada().Message,
            ConsultaDeContaErrors.LimiteDeConsultasExcedido().Message,
            new LimiteDeConsultasExcedidoException(TimeSpan.FromMinutes(1)).Message,
        ];

        textos.Should().OnlyContain(t => !t.Contains("52998224725", StringComparison.Ordinal) && !t.Contains("529.982", StringComparison.Ordinal));
        c.Consulta().ToString().Should().Contain(c.Processo.ToString());
    }

    private static async Task NaoBuscouAsync(CenarioDaConsultaDeConta c)
    {
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }
}

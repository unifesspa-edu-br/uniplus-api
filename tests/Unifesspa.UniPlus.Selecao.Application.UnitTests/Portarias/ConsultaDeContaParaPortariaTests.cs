namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class ConsultaDeContaParaPortariaTests
{
    [Fact]
    public async Task Consultar_ContaComEmailInstitucional_DevolveNomeECpfSemTermoNemRegistroNaPortaria()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Value.Should().Be(new ContaParaPortariaDto("Maria de Souza", "52998224725", false, false));
        await RegistrouUmaVez(c, SituacaoDaBuscaDeConta.Encontrada);
    }

    [Theory]
    [InlineData("maria@provedor.test")]
    [InlineData(null)]
    public async Task Consultar_ContaSemEmailInstitucional_RecusaSemDadoDaConta(string? email)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ContaCom(email);

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Error!.Code.Should().Be(PortariaErrorCodes.ContaSemEmailInstitucional);
        await RegistrouUmaVez(c, SituacaoDaBuscaDeConta.ContaSemEmailInstitucional);
    }

    [Fact]
    public async Task Consultar_PessoaComTermoVerificadoEmOutraPortaria_InformaOAproveitamento()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ComTermoVerificadoEmOutraPortaria();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Value!.TermoAproveitado.Should().BeTrue();
        resultado.Value.JaConstaNaPortaria.Should().BeFalse();
        await c.Portarias.DidNotReceiveWithAnyArgs().ListarAsync(default, default);
    }

    [Fact]
    public async Task Consultar_SemPermissaoNoProcesso_NaoLeOCorpoNemProcuraAConta()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.PodeDesignar = false;

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().NotBe(PortariaErrorCodes.NaoEncontrada);
        c.LeiturasDoCorpo.Should().Be(0);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await RegistrouUmaVez(c, SituacaoDaBuscaDeConta.BuscaNaoExecutada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_PermissaoNaUnidadeDaAnalise_AutorizaNaUnidadeCorrespondente(bool etapa)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(etapa);
        Guid unidade = etapa ? c.UnidadeDaEtapa : c.UnidadeDaFase;
        c.UnidadePermitida = unidade;
        (await c.ConsultarAsync()).IsSuccess.Should().BeTrue();
        await c.Verificador.Received().AvaliarAsync(Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext>(r => r.ResourceId == c.Portaria.Id && r.UnidadeProprietariaId == unidade), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultar_PermissaoEmOutraUnidade_RecusaSemLeituraProtegida(bool etapa)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(etapa);
        c.UnidadePermitida = etapa ? c.UnidadeDaFase : c.UnidadeDaEtapa;
        (await c.ConsultarAsync()).IsFailure.Should().BeTrue();
        c.LeiturasDoCorpo.Should().Be(0);
        await c.Portarias.DidNotReceiveWithAnyArgs().ObterComPessoasDasAnalisesAsync(default, default, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Consultar_PortariaQueNaoAlcancaAAnalisePermitida_NaoLeAsPessoas()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Portarias.ListarAnalisesAsync(default, default, default).ReturnsForAnyArgs([Guid.NewGuid()]);

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Error!.Code.Should().Be(PortariaErrorCodes.NaoEncontrada);
        await c.Portarias.DidNotReceiveWithAnyArgs().ObterComPessoasDasAnalisesAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Consultar_PortariaQueNaoExisteParaQuemDesigna_RespondeNaoEncontradaSemLerOCorpo()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Portarias.ObterComPessoasDasAnalisesAsync(default, default, default!, default)
            .ReturnsForAnyArgs((Domain.Entities.PortariaDeDesignacao?)null);

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Error!.Code.Should().Be(PortariaErrorCodes.NaoEncontrada);
        c.LeiturasDoCorpo.Should().Be(0);
        await RegistrouUmaVez(c, SituacaoDaBuscaDeConta.BuscaNaoExecutada);
    }

    [Fact]
    public async Task Consultar_ContaEncontrada_ReservaUmaSoVezParaAContaDeQuemConsulta()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        await c.ConsultarAsync();

        await c.Limite.Received(1).ReservarAsync("https://idp.exemplo/realms/unifesspa", "diogo.souza", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_SemContaParaOCpf_RecusaSemRepetirOCpf()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);

        Result<ContaParaPortariaDto> resultado = await c.ConsultarAsync();

        resultado.Error!.Code.Should().Be(ConsultaDeContaErrorCodes.ContaNaoEncontrada);
        resultado.Error.Message.Should().Contain("Peça à pessoa que acesse o Uni+").And.NotContain("529").And.NotContain("247");
        await RegistrouUmaVez(c, SituacaoDaBuscaDeConta.SemContaDisponivel);
    }

    [Fact]
    public void Textos_ConsultaRespostaEErros_NaoRepetemOCpf()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        string[] textos =
        [
            c.Consulta(Array.Empty<byte>()).ToString(),
            new PedidoDeConsultaDeConta("52998224725").ToString(),
            new ContaParaPortariaDto("Maria de Souza", "52998224725", false, false).ToString(),
            ConsultaDeContaErrors.ContaNaoEncontrada().Message,
            ConsultaDeContaErrors.LimiteDeConsultasExcedido().Message,
            new LimiteDeConsultasExcedidoException(TimeSpan.FromMinutes(1)).Message,
        ];

        textos.Should().OnlyContain(t => !t.Contains("52998224725", StringComparison.Ordinal) && !t.Contains("529.982", StringComparison.Ordinal));
    }

    private static async Task RegistrouUmaVez(CenarioDaConsultaPorPortaria c, SituacaoDaBuscaDeConta situacao)
    {
        await c.Registro.Received(1).RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), situacao, null, Arg.Any<CancellationToken>());
        await c.Registro.ReceivedWithAnyArgs(1).RegistrarFinalAsync(default!, default, default, default);
    }
}

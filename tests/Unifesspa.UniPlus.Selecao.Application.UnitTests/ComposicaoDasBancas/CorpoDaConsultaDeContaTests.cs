namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// O corpo da consulta só é lido depois da permissão na banca. Corpo ausente, ilegível ou de tipo incorreto recusa com
/// 400 e CPF vazio ou inválido recusa com 422, e as duas recusas deixam a busca não executada sem consumir o limite.
/// </summary>
public sealed class CorpoDaConsultaDeContaTests
{
    private const string CpfFicticioSoDigitos = CenarioDaConsultaDeConta.CpfSoComDigitos;

    public static TheoryData<string, string> CorposRecusadosCom400 => new()
    {
        { "", InvalidRequestErrorCodes.MissingBody },
        { "null", InvalidRequestErrorCodes.MissingBody },
        { "   ", InvalidRequestErrorCodes.Malformed },
        { "{", InvalidRequestErrorCodes.Malformed },
        { "texto que não é JSON", InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":\"" + CpfFicticioSoDigitos, InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":\"" + CpfFicticioSoDigitos + "\"} {}", InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":" + CpfFicticioSoDigitos + "}", InvalidRequestErrorCodes.InvalidValue },
        { "{\"cpf\":[\"" + CpfFicticioSoDigitos + "\"]}", InvalidRequestErrorCodes.InvalidValue },
        { "{\"cpf\":{\"numero\":\"" + CpfFicticioSoDigitos + "\"}}", InvalidRequestErrorCodes.InvalidValue },
        { "[\"" + CpfFicticioSoDigitos + "\"]", InvalidRequestErrorCodes.InvalidValue },
        { "\"" + CpfFicticioSoDigitos + "\"", InvalidRequestErrorCodes.InvalidValue },
    };

    [Theory]
    [MemberData(nameof(CorposRecusadosCom400))]
    public async Task Consultar_CorpoAusenteIlegivelOuDeTipoIncorreto_Recusa400DepoisDaPermissaoESemConsumirLimite(string corpo, string codigo)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(Encoding.UTF8.GetBytes(corpo)));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
        resultado.Error!.Code.Should().Be(codigo);
        resultado.Error.Message.Should().NotContain(CpfFicticioSoDigitos).And.NotContain("numero");
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Fact]
    public async Task Consultar_CorpoComBytesQueNaoSaoUtf8_RecusaComoIlegivelSemRepetirOCorpo()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        byte[] corpo = [.. Encoding.UTF8.GetBytes("{\"cpf\":\""), 0xFF, 0xFE, .. Encoding.UTF8.GetBytes("\"}")];

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(corpo));

        resultado.Error!.Code.Should().Be(InvalidRequestErrorCodes.Malformed);
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"cpf\":null}")]
    [InlineData("{\"cpf\":\"\"}")]
    [InlineData("{\"outro\":\"valor\"}")]
    public async Task Consultar_CorpoSemCpf_RecusaComCpfVazioNoCampoCpf(string corpo)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(Encoding.UTF8.GetBytes(corpo)));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("cpf");
        recusa.Error.Code.Should().Be("Cpf.Vazio");
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Theory]
    [InlineData("{\"cpf\":\"111.111.111-11\"}")]
    [InlineData("{\"cpf\":\"529.982.247-24\"}")]
    [InlineData("{\"cpf\":\"abc\"}")]
    public async Task Consultar_CorpoComCpfInvalido_RecusaComCpfInvalidoNoCampoCpf(string corpo)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(Encoding.UTF8.GetBytes(corpo)));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("cpf");
        recusa.Error.Code.Should().Be("Cpf.Invalido");
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Theory]
    [InlineData("{\"cpf\":\"529.982.247-25\"}")]
    [InlineData("{\"Cpf\":\"52998224725\"}")]
    [InlineData("{\"cpf\":\"529.982.247-25\",\"campoQueNaoExiste\":1}")]
    [InlineData("  {\"cpf\":\"529.982.247-25\"}\n")]
    public async Task Consultar_CorpoComCpfValido_BuscaAContaComOsOnzeDigitos(string corpo)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(Encoding.UTF8.GetBytes(corpo)));

        resultado.Value!.Cpf.Should().Be(CpfFicticioSoDigitos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"cpf\":52998224725}")]
    [InlineData("{}")]
    public async Task Consultar_CorpoInvalidoSemPermissao_RecusaComOMesmoNaoEncontradoDeCorpoValido(string corpo)
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.UnidadeConcedida = Guid.NewGuid();
        Result<ContaParaDesignacaoDto> comCorpoValido = await c.Consultar(c.Consulta());
        c.Registro.ClearReceivedCalls();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.ConsultaComCorpo(Encoding.UTF8.GetBytes(corpo)));

        resultado.Error.Should().Be(comCorpoValido.Error);
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        c.LeiturasDoCorpo.Should().Be(0);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_ComPermissao_LeOCorpoUmaUnicaVez()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.IsSuccess.Should().BeTrue();
        c.LeiturasDoCorpo.Should().Be(1);
    }

    [Fact]
    public async Task Consultar_SemPermissaoNaBanca_NaoLeOCorpo()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.UnidadeConcedida = Guid.NewGuid();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        c.LeiturasDoCorpo.Should().Be(0);
    }

    [Fact]
    public async Task Consultar_NaEtapaQueNaoSeResolve_NaoLeOCorpo()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta(etapa: Guid.NewGuid()));

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        c.LeiturasDoCorpo.Should().Be(0);
    }

    [Fact]
    public async Task Consultar_LeituraDoCorpoQueFalha_RegistraABuscaNaoExecutadaESegueAFalhaSemConsumirLimite()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        IOException falha = new("A leitura do corpo falhou.");
        c.FalhaDaLeituraDoCorpo = falha;

        Func<Task<Result<ContaParaDesignacaoDto>>> consulta = () => c.Consultar(c.Consulta());

        (await consulta.Should().ThrowAsync<IOException>()).Which.Should().BeSameAs(falha);
        c.LeiturasDoCorpo.Should().Be(1);
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    private static async Task ConferirBuscaNaoExecutadaAsync(CenarioDaConsultaDeConta c)
    {
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }
}

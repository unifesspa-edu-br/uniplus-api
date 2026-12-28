namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// O corpo da consulta só é lido depois da permissão. Corpo ausente, ilegível ou de tipo incorreto recusa com 400 e CPF vazio
/// ou inválido recusa com 422, e as duas recusas deixam a busca não executada sem consumir o limite.
/// </summary>
public sealed class CorpoDaConsultaPorPortariaTests
{
    private const string CpfSoComDigitos = "52998224725";

    public static TheoryData<string, string> CorposRecusadosCom400 => new()
    {
        { "", InvalidRequestErrorCodes.MissingBody },
        { "null", InvalidRequestErrorCodes.MissingBody },
        { "   ", InvalidRequestErrorCodes.Malformed },
        { "{", InvalidRequestErrorCodes.Malformed },
        { "texto que não é JSON", InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":\"" + CpfSoComDigitos, InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":\"" + CpfSoComDigitos + "\"} {}", InvalidRequestErrorCodes.Malformed },
        { "{\"cpf\":" + CpfSoComDigitos + "}", InvalidRequestErrorCodes.InvalidValue },
        { "{\"cpf\":[\"" + CpfSoComDigitos + "\"]}", InvalidRequestErrorCodes.InvalidValue },
        { "{\"cpf\":{\"numero\":\"" + CpfSoComDigitos + "\"}}", InvalidRequestErrorCodes.InvalidValue },
        { "[\"" + CpfSoComDigitos + "\"]", InvalidRequestErrorCodes.InvalidValue },
        { "\"" + CpfSoComDigitos + "\"", InvalidRequestErrorCodes.InvalidValue },
    };

    [Theory]
    [MemberData(nameof(CorposRecusadosCom400))]
    public async Task Consultar_CorpoAusenteIlegivelOuDeTipoIncorreto_Recusa400SemConsumirLimite(string corpo, string codigo)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(Encoding.UTF8.GetBytes(corpo));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
        resultado.Error!.Code.Should().Be(codigo);
        resultado.Error.Message.Should().NotContain(CpfSoComDigitos).And.NotContain("numero");
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Fact]
    public async Task Consultar_CorpoComBytesQueNaoSaoUtf8_RecusaComoIlegivel()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        byte[] corpo = [.. Encoding.UTF8.GetBytes("{\"cpf\":\""), 0xFF, 0xFE, .. Encoding.UTF8.GetBytes("\"}")];

        Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(corpo);

        resultado.Error!.Code.Should().Be(InvalidRequestErrorCodes.Malformed);
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Theory]
    [InlineData("{}", "Cpf.Vazio")]
    [InlineData("{\"cpf\":null}", "Cpf.Vazio")]
    [InlineData("{\"cpf\":\"\"}", "Cpf.Vazio")]
    [InlineData("{\"outro\":\"valor\"}", "Cpf.Vazio")]
    [InlineData("{\"cpf\":\"111.111.111-11\"}", "Cpf.Invalido")]
    [InlineData("{\"cpf\":\"529.982.247-24\"}", "Cpf.Invalido")]
    [InlineData("{\"cpf\":\"abc\"}", "Cpf.Invalido")]
    public async Task Consultar_CpfVazioOuInvalido_RecusaNoCampoCpfSemConsumirLimite(string corpo, string codigo)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(Encoding.UTF8.GetBytes(corpo));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code).Should().Be(("cpf", codigo));
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Theory]
    [InlineData("{\"cpf\":\"529.982.247-25\"}")]
    [InlineData("{\"Cpf\":\"52998224725\"}")]
    [InlineData("{\"cpf\":\"529.982.247-25\",\"campoQueNaoExiste\":1}")]
    [InlineData("  {\"cpf\":\"529.982.247-25\"}\n")]
    public async Task Consultar_CorpoComCpfValido_DevolveOsOnzeDigitos(string corpo)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(Encoding.UTF8.GetBytes(corpo));

        resultado.Value!.Cpf.Should().Be(CpfSoComDigitos);
        c.LeiturasDoCorpo.Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"cpf\":52998224725}")]
    [InlineData("{}")]
    public async Task Consultar_CorpoInvalidoSemPermissao_RecusaPelaPermissaoSemLerOCorpo(string corpo)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.PodeDesignar = false;
        Result<ContaParaPortariaDto> comCorpoValido = await c.ConsultarAsync();
        c.Registro.ClearReceivedCalls();

        Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(Encoding.UTF8.GetBytes(corpo));

        resultado.Error.Should().Be(comCorpoValido.Error);
        c.LeiturasDoCorpo.Should().Be(0);
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    [Fact]
    public async Task Consultar_LeituraDoCorpoQueFalha_RegistraABuscaNaoExecutadaESegueAFalha()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        IOException falha = new("A leitura do corpo falhou.");
        c.FalhaDaLeituraDoCorpo = falha;

        Func<Task<Result<ContaParaPortariaDto>>> consulta = () => c.ConsultarAsync();

        (await consulta.Should().ThrowAsync<IOException>()).Which.Should().BeSameAs(falha);
        await ConferirBuscaNaoExecutadaAsync(c);
    }

    private static async Task ConferirBuscaNaoExecutadaAsync(CenarioDaConsultaPorPortaria c)
    {
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }
}

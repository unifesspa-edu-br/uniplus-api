namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using OpenTelemetry.Instrumentation.Http;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>CPF, token e segredo não aparecem em registro algum, no nível mais detalhado, nem no rastreamento.</summary>
public sealed class SigiloDaConsultaTests
{
    private static readonly Cpf Pessoa = PersonasDeTeste.FernandaDrumond;

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":true}]}""", null)]
    [InlineData(HttpStatusCode.OK, """{"resultados":[]}""", "Enviados=1 Respondidos=0")]
    [InlineData(HttpStatusCode.OK, """{"cpf":"69959836371"}""", "Motivo=RespostaInesperada Causa=JsonException")]
    [InlineData(HttpStatusCode.Unauthorized, """{"detail":"69959836371"}""", "Motivo=AcessoRecusado Status=401")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"detail":"69959836371"}""", "Motivo=RespostaInesperada Status=422")]
    public async Task Consultar_QualquerResposta_RegistraSemCpfTokenNemSegredo(HttpStatusCode status, string corpo, string? registro)
    {
        using CenarioDaApiAcademica cenario = new(_ => RespostasSimuladas.Json(corpo, status));

        await cenario.ConsultarUmaPessoaAsync();

        ConferirSigilo(cenario);
        RegistrosDaConsulta(cenario).Should().HaveCount(registro is null ? 0 : 1).And.OnlyContain(texto => texto.EndsWith(registro!));
    }

    [Fact]
    public async Task Consultar_FalhaNoRefit_RegistraSoOTipoDaCausa()
    {
        using CenarioDaApiAcademica cenario = new((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("sem rota")));

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.Relogio.ConcluirEsperaAsync(TimeSpan.FromMilliseconds(200));
        await consulta;

        ConferirSigilo(cenario);
        RegistrosDaConsulta(cenario).Should().Equal(
            "A consulta do vínculo ativo na API acadêmica falhou. Motivo=Indisponivel Causa=HttpRequestException");
    }

    [Fact]
    public async Task Consultar_KeycloakRecusaACredencial_RegistraSemOSegredo()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        using HttpResponseMessage recusa = new(HttpStatusCode.Unauthorized);
        cenario.DoKeycloak = _ => Task.FromResult(recusa);

        await cenario.ConsultarUmaPessoaAsync();

        ConferirSigilo(cenario);
        cenario.Registros.Mensagens.Select(mensagem => mensagem.Texto).Should().Contain(
            "O Keycloak recusou a autenticação client_credentials do cliente do serviço da API acadêmica. ClientId=cliente-da-api-academica Status=401");
    }

    [Fact]
    public async Task Consultar_PedidoDeTokenEConsulta_FicamForaDoRastreamento()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        HttpClientTraceInstrumentationOptions rastreamento = cenario.Servico<IOptions<HttpClientTraceInstrumentationOptions>>().Value;

        await cenario.ConsultarUmaPessoaAsync();

        cenario.Requisicoes.Should().HaveCount(2).And.OnlyContain(requisicao => !rastreamento.FilterHttpRequestMessage!(requisicao));
    }

    [Fact]
    public void Pedido_EmTexto_NaoImprimeOsCpfs() =>
        new ConsultaDeVinculoRequest([Pessoa.Valor]).ToString().Should().Be(nameof(ConsultaDeVinculoRequest));

    private static void ConferirSigilo(CenarioDaApiAcademica cenario)
    {
        string registros = string.Join('\n', cenario.Registros.Mensagens.Select(mensagem => mensagem.Texto));

        registros.Should().NotBeEmpty();
        registros.Should().NotContainAny(Pessoa.Valor, Pessoa.Formatado, "token-1", "token-2", CenarioDaApiAcademica.Segredo);
    }

    private static IEnumerable<string> RegistrosDaConsulta(CenarioDaApiAcademica cenario) => cenario.Registros.Mensagens
        .Where(mensagem => mensagem.Categoria == typeof(ConsultaDoVinculoNaApiAcademica).FullName)
        .Select(mensagem => mensagem.Texto);
}

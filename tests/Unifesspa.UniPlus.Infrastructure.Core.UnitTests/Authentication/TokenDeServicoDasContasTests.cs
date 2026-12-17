namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication.ManipuladorDeRespostasSimulado;

public sealed class TokenDeServicoDasContasTests : IDisposable
{
    private readonly CenarioDaConsultaDeConta _cenario = CenarioDaConsultaDeConta.Criar();

    public void Dispose() => _cenario.Dispose();

    [Fact(DisplayName = "Pede o token por client_credentials com as credenciais no corpo, nunca no endereço")]
    public async Task ObterAsync_PedeOTokenPorClientCredentials()
    {
        string token = await _cenario.Token.ObterAsync(CancellationToken.None);

        token.Should().Be("token-de-teste");
        RequisicaoRegistrada pedido = _cenario.Rede.PedidosDeToken.Should().ContainSingle().Subject;
        pedido.Metodo.Should().Be(HttpMethod.Post);
        pedido.Endereco.Query.Should().BeEmpty();
        pedido.Corpo.Should().Contain("grant_type=client_credentials").And.Contain("client_id=cliente-de-teste")
            .And.Contain($"client_secret={CenarioDaConsultaDeConta.Segredo}");
    }

    [Fact(DisplayName = "Reaproveita o token guardado até perto de vencer")]
    public async Task ObterAsync_TokenVigente_NaoPedeOutro()
    {
        await _cenario.Token.ObterAsync(CancellationToken.None);
        _cenario.Relogio.Advance(TimeSpan.FromSeconds(200));

        await _cenario.Token.ObterAsync(CancellationToken.None);

        _cenario.Rede.PedidosDeToken.Should().ContainSingle();
    }

    [Fact(DisplayName = "Pede outro token quando falta menos que a margem para o vencimento")]
    public async Task ObterAsync_PertoDeVencer_RenovaOToken()
    {
        await _cenario.Token.ObterAsync(CancellationToken.None);
        _cenario.Relogio.Advance(TimeSpan.FromSeconds(271));

        await _cenario.Token.ObterAsync(CancellationToken.None);

        _cenario.Rede.PedidosDeToken.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Pedidos simultâneos com o token vencido fazem uma só renovação")]
    public async Task ObterAsync_PedidosSimultaneos_RenovamUmaVez()
    {
        string[] tokens = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _cenario.Token.ObterAsync(CancellationToken.None)));

        tokens.Should().OnlyContain(token => token == "token-de-teste");
        _cenario.Rede.PedidosDeToken.Should().ContainSingle();
    }

    [Fact(DisplayName = "Descartar só esquece o token que ainda é o guardado")]
    public async Task Descartar_TokenDiferenteDoGuardado_NaoEsquece()
    {
        await _cenario.Token.ObterAsync(CancellationToken.None);

        _cenario.Token.Descartar("outro-token");
        await _cenario.Token.ObterAsync(CancellationToken.None);

        _cenario.Rede.PedidosDeToken.Should().ContainSingle();
    }

    [Theory(DisplayName = "Token recusado, sem token ou sem validade é falha da consulta")]
    [InlineData(HttpStatusCode.BadRequest, "{}")]
    [InlineData(HttpStatusCode.OK, """{ "expires_in": 300 }""")]
    [InlineData(HttpStatusCode.OK, """{ "access_token": "x" }""")]
    [InlineData(HttpStatusCode.OK, "null")]
    public async Task ObterAsync_RespostaSemTokenValido_LancaFalhaDaConsulta(HttpStatusCode status, string corpo)
    {
        _cenario.Rede.DoToken = _ => Resposta(status, corpo);

        Func<Task> obter = () => _cenario.Token.ObterAsync(CancellationToken.None);

        await obter.Should().ThrowAsync<ContasIndisponiveisException>();
    }
}

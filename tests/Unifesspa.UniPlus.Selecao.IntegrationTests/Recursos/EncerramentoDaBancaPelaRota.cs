namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O pedido de encerramento de uma banca da unidade CEPS pela API, e a leitura da recusa dele.</summary>
internal static class EncerramentoDaBancaPelaRota
{
    internal static async Task<HttpResponseMessage> EncerrarAsync(CascadingFixture fixture, string rota)
    {
        string conta = $"gestora.ficticia.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.BancasDesignar.Codigo);
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await cliente.SendAsync(pedido);
    }

    internal static async Task ExigirPendenciaAsync(HttpResponseMessage resposta, string mensagem)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        (documento.RootElement.GetProperty("code").GetString(), documento.RootElement.GetProperty("detail").GetString())
            .Should().Be(("uniplus.selecao.cadastro_de_bancas.banca_com_pendencias", mensagem));
    }
}

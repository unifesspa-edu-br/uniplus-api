namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Net.Http.Headers;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed record PersonaDoPedido(string Conta, string Cpf, string Nome)
{
    internal static PersonaDoPedido Fernanda { get; } = new("conta-fernanda-drumond", PersonasDeTeste.FernandaDrumond.Valor, PersonasDeTeste.NomeFernandaDrumond);
    internal static PersonaDoPedido Kevin { get; } = new("conta-kevin-carvalho", PersonasDeTeste.KevinCarvalho.Valor, PersonasDeTeste.NomeKevinCarvalho);
}

internal static class PedidoDaPersona
{
    internal static HttpRequestMessage Criar(HttpMethod metodo, string rota, string recurso, PersonaDoPedido persona)
    {
        HttpRequestMessage pedido = CriarPedidoBase(metodo, rota, recurso);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, persona.Conta);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, persona.Cpf);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, persona.Nome);
        return pedido;
    }

    internal static HttpRequestMessage CriarComChaveDeIdempotencia(HttpMethod metodo, string rota, string recurso, PersonaDoPedido persona)
    {
        HttpRequestMessage pedido = Criar(metodo, rota, recurso, persona);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return pedido;
    }

    internal static HttpRequestMessage CriarParaAdministrador(HttpMethod metodo, string rota, string recurso)
    {
        HttpRequestMessage pedido = CriarPedidoBase(metodo, rota, recurso);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return pedido;
    }

    private static HttpRequestMessage CriarPedidoBase(HttpMethod metodo, string rota, string recurso)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
        return pedido;
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>Os pedidos pela API do reexame de recurso e o cadastro de que ele parte.</summary>
internal static class ReexamePelaRotaDeTeste
{
    internal const string Lista = "reexames-de-recurso";

    internal static string Aberto(RecursoComReenvio recurso) => $"{Lista}/{recurso.RecursoId}";

    internal static string Arquivo(RecursoComReenvio recurso) => Arquivo(recurso, recurso.ArquivoId);

    internal static string Arquivo(RecursoComReenvio recurso, Guid arquivoId) => $"{Aberto(recurso)}/arquivos/{arquivoId}/acesso";

    internal static async Task<CadastroParaParecer> ComParecerAsync(ParecerPelaRotaDeTeste parecer)
    {
        CadastroParaParecer cadastro = await parecer.NovoCadastroAsync(parecer.Designacao);
        await parecer.ConcluirAsync(cadastro);
        return cadastro;
    }

    internal static object Conclusao(ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro) =>
        new
        {
            itens = new[]
            {
                new
                {
                    itemId = cadastro.ItemId,
                    resultado = Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(ResultadoDoItemDoParecer.NaoAceito),
                    motivoId = parecer.MotivoDesfavoravel,
                    texto = "O documento anexado no recurso segue ilegível.",
                },
            },
        };

    internal static Task<HttpResponseMessage> ConcluirAsync(CascadingFixture fixture, ParecerPelaRotaDeTeste parecer,
        CadastroParaParecer cadastro, RecursoComReenvio recurso, string conta) =>
        EnviarConclusaoAsync(fixture, parecer, recurso, conta, Conclusao(parecer, cadastro));

    internal static async Task<HttpResponseMessage> EnviarConclusaoAsync(CascadingFixture fixture, ParecerPelaRotaDeTeste parecer,
        RecursoComReenvio recurso, string conta, object corpo)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Post, parecer.Leitura.Rota($"{Aberto(recurso)}/conclusao"), conta);
        pedido.Content = JsonContent.Create(corpo);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<HttpResponseMessage> ObterAsync(
        WebApplicationFactory<HostAssemblyMarker> host, ParecerPelaRotaDeTeste parecer, string caminho, string conta)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, parecer.Leitura.Rota(caminho), conta);
        using HttpClient cliente = host.CreateClient();
        return await cliente.SendAsync(pedido);
    }

    private static HttpRequestMessage Pedido(HttpMethod metodo, string rota, string conta)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return pedido;
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class InscricaoDepoisDaRetificacao
{
    internal static async Task<Guid> EnviarAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo}/inscricao";
        using HttpRequestMessage inicio = PedidoDeKevin(HttpMethod.Post, rota, "inscricao");
        using HttpResponseMessage iniciada = await cliente.SendAsync(inicio);
        iniciada.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument rascunho = JsonDocument.Parse(await iniciada.Content.ReadAsStringAsync());
        FormularioApresentadoDoProcessoDto[] formularios = await CriaInscricoesDoRetrato.LerFormulariosAsync(cliente, rota);
        InscricaoRequest conteudo = await CriaInscricoesDoRetrato.ConteudoAsync(servicos, processo, formularios);
        await EnviarEConferirComprovanteAsync(cliente, rota, rascunho.RootElement, conteudo);
        return rascunho.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task EnviarEConferirComprovanteAsync(HttpClient cliente, string rota, JsonElement rascunho, InscricaoRequest conteudo)
    {
        Dictionary<string, JsonElement> respostas = new(conteudo.Respostas!, StringComparer.Ordinal);
        respostas["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor);
        respostas["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeKevinCarvalho);
        respostas["EMAIL"] = JsonSerializer.SerializeToElement("kevin.carvalho@example.com");
        using HttpRequestMessage envio = PedidoDeKevin(HttpMethod.Post, rota + "/envio", "recibo-da-inscricao");
        envio.Headers.TryAddWithoutValidation("If-Match", rascunho.GetProperty("eTag").GetString());
        envio.Content = JsonContent.Create(conteudo with { Respostas = respostas });
        using HttpResponseMessage resposta = await cliente.SendAsync(envio);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        Guid inscricao = rascunho.GetProperty("id").GetGuid();
        using HttpRequestMessage pedido = PedidoDeKevin(HttpMethod.Get, $"/api/selecao/inscricoes/{inscricao}/comprovantes/1", "comprovante-inscricao");
        using HttpResponseMessage comprovante = await cliente.SendAsync(pedido);
        comprovante.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static HttpRequestMessage PedidoDeKevin(HttpMethod metodo, string rota, string recurso) =>
        PedidoDaPersona.CriarComChaveDeIdempotencia(metodo, rota, recurso, PersonaDoPedido.Kevin);

}

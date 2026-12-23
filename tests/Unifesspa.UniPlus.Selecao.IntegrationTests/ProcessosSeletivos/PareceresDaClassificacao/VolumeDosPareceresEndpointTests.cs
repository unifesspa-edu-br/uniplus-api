namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Diagnostics;
using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using Xunit.Abstractions;

[Collection(CascadingCollection.Name)]
[Trait("Categoria", "Medicao")]
public sealed class VolumeDosPareceresEndpointTests(CascadingFixture fixture, ITestOutputHelper saida)
{
    [Fact(DisplayName = "O pedido com mil pareceres desfavoráveis grava todos, e o segundo, com outro texto, substitui todos")]
    public async Task Emitir_MilPareceres_GravaESubstituiTodos()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(CenarioDoParecerSobreOCalculo.Eliminada + InscricoesDoPedidoDeParecer.Limite);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();
        ContadorDeComandosDoParecer contador = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = CriarServidor(contador);
        using HttpClient cliente = servidor.CreateClient();
        Guid[] eliminadas = pessoas[CenarioDoParecerSobreOCalculo.Eliminada..];

        await MedirAsync("primeiros", contador, () => EnviarAsync(banca, cliente, conta, calculo, eliminadas, "Fundamentação fictícia"));
        await MedirAsync("substitutos", contador, () => EnviarAsync(banca, cliente, conta, calculo, eliminadas, "Outra fundamentação fictícia"));

        (await banca.Cenario.LerPareceresAsync()).Count(static parecer => parecer.SubstituiId is not null).Should().Be(InscricoesDoPedidoDeParecer.Limite);
    }

    private static Task<HttpResponseMessage> EnviarAsync(
        BancaDoParecerPeloEndpoint banca, HttpClient cliente, string conta, CalculoDaClassificacao calculo, Guid[] pessoas, string texto) =>
        banca.EnviarAsync(conta, JsonSerializer.Serialize(new
        {
            calculoId = calculo.Id,
            motivoId = banca.Cenario.MotivoDesfavoravel,
            inscricaoIds = pessoas,
            itensDescumpridos = new[] { "3.8", "9.2" },
            textoComplementar = texto,
        }), Guid.NewGuid().ToString(), servidor: cliente);

    private async Task MedirAsync(string caso, ContadorDeComandosDoParecer contador, Func<Task<HttpResponseMessage>> enviar)
    {
        contador.Reiniciar();
        Stopwatch relogio = Stopwatch.StartNew();
        using HttpResponseMessage resposta = await enviar();
        relogio.Stop();
        (int comandos, double comATrava) = contador.Ler();
        string medida = FormattableString.Invariant(
            $"MEDICAO pareceres da classificacao caso={caso} tempoTotalMs={relogio.Elapsed.TotalMilliseconds:F2} tempoComATravaPresaMs={comATrava:F2} comandosSql={comandos}");
        saida.WriteLine(medida);
        Console.WriteLine(medida);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarServidor(ContadorDeComandosDoParecer contador) =>
        fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(contador, new ObservadorDoCommitDoParecer(contador)))));
}

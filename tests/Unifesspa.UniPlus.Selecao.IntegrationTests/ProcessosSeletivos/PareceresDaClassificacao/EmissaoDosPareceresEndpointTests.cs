namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class EmissaoDosPareceresEndpointTests(CascadingFixture fixture)
{
    private const string Texto = "Fundamentação fictícia reservada da banca";

    [Theory(DisplayName = "Quem preside e quem só integra a banca assinam sozinhos o parecer desfavorável")]
    [InlineData(FuncaoNaBanca.Integrante)]
    [InlineData(FuncaoNaBanca.Presidencia)]
    public async Task Emitir_Desfavoravel_GravaEDevolveORecibo(FuncaoNaBanca funcao)
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync(funcao);

        using HttpResponseMessage resposta = await banca.DesfavoravelAsync(conta, calculo, Texto, pessoas[5]);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument recibo = JsonDocument.Parse(corpo);
        recibo.RootElement.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("quantidadeDePareceres", "decididoEm");
        recibo.RootElement.GetProperty("quantidadeDePareceres").GetInt32().Should().Be(1);
        Conferir((await banca.Cenario.LerPareceresAsync()).Should().ContainSingle().Which, calculo, conta);
    }

    private static void Conferir(ParecerDaClassificacao parecer, CalculoDaClassificacao calculo, string conta)
    {
        (parecer.CalculoId, parecer.Sentido, parecer.DecididoPorConta).Should().Be((calculo.Id, SentidoDoMotivo.Desfavoravel, conta));
        parecer.ItensDescumpridos.Should().ContainSingle().Which.Item.Should().Be("3.8");
        Encoding.UTF8.GetString(parecer.TextoComplementar!.ParaBytes()).Should().NotContain(Texto);
    }

    [Fact(DisplayName = "A banca dá o parecer antes de a fase do resultado começar, a várias pessoas num só pedido")]
    public async Task Emitir_AntesDoInicioDaFase_GravaUmParecerPorPessoa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture, DateTimeOffset.UtcNow.AddDays(30));
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);

        using HttpResponseMessage resposta = await banca.FavoravelAsync(await banca.IntegranteAsync(), calculo, pessoas[..5]);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await banca.Cenario.LerPareceresAsync()).Select(static parecer => parecer.InscricaoId).Should().BeEquivalentTo(pessoas[..5]);
    }

    [Fact(DisplayName = "Outro integrante com o mesmo conteúdo recebe que o parecer já foi dado, e com conteúdo diferente o substitui")]
    public async Task Emitir_OutroIntegrante_RepetidoOuSubstitui()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string outro = await banca.IntegranteAsync();
        using HttpResponseMessage primeira = await banca.DesfavoravelAsync(await banca.IntegranteAsync(), calculo, Texto, pessoas[5]);

        using HttpResponseMessage repetida = await banca.DesfavoravelAsync(outro, calculo, Texto, pessoas[5]);
        using HttpResponseMessage diferente = await banca.DesfavoravelAsync(outro, calculo, "Outra fundamentação fictícia", pessoas[5]);

        new[] { primeira.StatusCode, repetida.StatusCode, diferente.StatusCode }.Should().Equal(
            HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity, HttpStatusCode.OK);
        (await repetida.Content.ReadAsStringAsync()).Should().Contain("parecer_repetido").And.NotContain(Texto);
        List<ParecerDaClassificacao> pareceres = await banca.Cenario.LerPareceresAsync();
        pareceres.Select(static parecer => parecer.SubstituiId).Should().Equal(null, pareceres[0].Id);
    }

    [Fact(DisplayName = "Depois de um cálculo novo, o mesmo parecer é registrado de novo e substitui o anterior")]
    public async Task Emitir_MesmoConteudoEmCalculoNovo_Registra()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        string conta = await banca.IntegranteAsync();
        using HttpResponseMessage primeira = await banca.FavoravelAsync(conta, await banca.Cenario.CalcularAsync(pessoas), pessoas[0]);

        using HttpResponseMessage segunda = await banca.FavoravelAsync(conta, await banca.Cenario.CalcularAsync(pessoas), pessoas[0]);

        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
        List<ParecerDaClassificacao> pareceres = await banca.Cenario.LerPareceresAsync();
        pareceres.Select(static parecer => parecer.SubstituiId).Should().Equal(null, pareceres[0].Id);
    }

    [Fact(DisplayName = "A mesma chave com o mesmo corpo devolve o mesmo recibo, sem parecer novo; com outro corpo, é recusada")]
    public async Task Emitir_MesmaChave_NaoRegistraDeNovo()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();
        string chave = Guid.NewGuid().ToString();
        object Pedido(Guid pessoa) => new { calculoId = calculo.Id, motivoId = banca.Cenario.MotivoFavoravel, inscricaoIds = new[] { pessoa } };

        using HttpResponseMessage primeira = await banca.PostarAsync(conta, Pedido(pessoas[0]), chave);
        using HttpResponseMessage repetida = await banca.PostarAsync(conta, Pedido(pessoas[0]), chave);
        using HttpResponseMessage outroCorpo = await banca.PostarAsync(conta, Pedido(pessoas[1]), chave);

        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await outroCorpo.Content.ReadAsStringAsync()).Should().Contain("uniplus.idempotency.body_mismatch");
        (await banca.Cenario.LerPareceresAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "O texto complementar não aparece em claro em nenhum registro de execução")]
    public async Task Emitir_ComTexto_NaoApareceNosRegistros()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        LogsCapturados registros = new();
        await using WebApplicationFactory<HostAssemblyMarker> servidor = fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(
            servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(registros)))));
        using HttpClient cliente = servidor.CreateClient();
        string pedido = JsonSerializer.Serialize(new { calculoId = calculo.Id, motivoId = banca.Cenario.MotivoDesfavoravel, inscricaoIds = new[] { pessoas[5] }, textoComplementar = Texto });

        using HttpResponseMessage resposta = await banca.EnviarAsync(await banca.IntegranteAsync(), pedido, Guid.NewGuid().ToString(), servidor: cliente);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        registros.Mensagens.Should().NotBeEmpty().And.NotContain(static mensagem => mensagem.Contains(Texto, StringComparison.Ordinal));
    }
}

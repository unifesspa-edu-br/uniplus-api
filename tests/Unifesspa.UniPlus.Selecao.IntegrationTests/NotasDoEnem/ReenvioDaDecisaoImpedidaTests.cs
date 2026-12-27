namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesAlteradas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReenvioDaDecisaoImpedidaTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A cifra danificada produz falha sem divulgar dados e mantém a decisão na lista")]
    public async Task Reenviar_PropostaDanificada_RegistraFalhaSemDados()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarAsync(fixture, host, cenario, 1);
        await EstragarPropostaAsync(fixture, decisao.DecisaoId);
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> capturador = host.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        JsonElement resposta = await ReenviarAsync(capturador, cenario, decisao.DecisaoId, Guid.NewGuid().ToString());
        ConferirResposta(resposta, "FALHOU", "FALHA_TECNICA");
        ConferirDadosProtegidos(resposta.GetRawText(), string.Join('\n', logs.Mensagens));
        await ConferirFalhaGravadaAsync(host, cenario, decisao);
    }

    [Fact(DisplayName = "A decisão anterior à publicação impede o reenvio pela falta de configuração")]
    public async Task Reenviar_DecisaoAnteriorAPublicacao_RegistraImpedimento()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarAsync(fixture, host, cenario, 1);
        await MudarDataAsync(fixture, decisao.DecisaoId, DateTimeOffset.UtcNow.AddYears(-2));
        JsonElement linha = (await ListarAsync(host, cenario)).EnumerateArray().Should().ContainSingle().Which;
        linha.GetProperty("decisaoId").GetGuid().Should().Be(decisao.DecisaoId);
        DecisoesPorAplicarDataECifraTests.ConferirSituacao(linha, "PRECISA_DE_ACAO", "CONFIGURACAO_INDISPONIVEL");
        JsonElement resposta = await ReenviarAsync(host, cenario, decisao.DecisaoId, Guid.NewGuid().ToString());
        ConferirResposta(resposta, "IMPEDIDA", "CONFIGURACAO_INDISPONIVEL");
        await ConferirEfeitosAsync(host, decisao, 0, 0, 0, 1);
    }

    private static void ConferirResposta(JsonElement resposta, string resultado, string causa)
    {
        resposta.GetProperty("resultado").GetProperty("codigo").GetString().Should().Be(resultado);
        resposta.GetProperty("causa").GetProperty("codigo").GetString().Should().Be(causa);
    }

    private static void ConferirDadosProtegidos(string resposta, string mensagens)
    {
        mensagens.Should().NotBeEmpty();
        foreach (string texto in new[] { resposta, mensagens })
            texto.Should().NotContain(Pessoas[1].Nome).And.NotContain(Pessoas[1].Cpf).And.NotMatchRegex(@"(?<![.,:\d])\b900\b");
    }

    private static async Task ConferirFalhaGravadaAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, DecisaoDeRecursoSobreNotaEvent decisao)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ReenvioDaDecisaoSobreNota registro = await banco.Set<ReenvioDaDecisaoSobreNota>().SingleAsync(x => x.DecisaoId == decisao.DecisaoId);
        registro.Resultado.Should().Be(ResultadoDoReenvioDaDecisao.Falhou);
        registro.Causa.Should().Be(CausaDaDecisaoPorAplicar.FalhaTecnica);
        await ConferirEfeitosAsync(host, decisao, 0, 0, 0, 1);
        (await ListarAsync(host, cenario)).EnumerateArray().Select(x => x.GetProperty("decisaoId").GetGuid()).Should().ContainSingle().Which.Should().Be(decisao.DecisaoId);
    }
}

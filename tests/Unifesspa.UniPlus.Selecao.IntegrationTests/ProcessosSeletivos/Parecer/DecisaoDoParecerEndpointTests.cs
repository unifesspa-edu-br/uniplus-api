namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class DecisaoDoParecerEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Decidir_IndeferimentoDeUmaInscricao_GravaADecisaoEDevolveORecibo()
    {
        await using CenarioDoParecerDaBanca cenario = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid inscricao = (await cenario.CriarInscricoesAsync(1)).Single();
        const string texto = "Fundamentação fictícia do parecer";
        string pedido = JsonSerializer.Serialize(new { resultado = "INDEFERIDA", motivoId = cenario.MotivoDesfavoravelId, inscricaoIds = new[] { inscricao }, textoComplementar = texto });
        using HttpResponseMessage resposta = await cenario.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        string diagnostico = resposta.StatusCode == HttpStatusCode.OK ? "" : await cenario.DiagnosticoDaInscricaoAsync(inscricao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, $"{corpo}\n{diagnostico}");
        corpo.Should().NotContain(texto);
        using JsonDocument recibo = JsonDocument.Parse(corpo);
        recibo.RootElement.GetProperty("quantidadeDeDecisoes").GetInt32().Should().Be(1);
        LinhaDaDecisao linha = (await cenario.LerDecisoesAsync()).Should().ContainSingle().Subject;
        Conferir(linha, inscricao, cenario, texto);
    }

    [Fact]
    public async Task Decidir_SemTextoComplementar_GravaADecisao()
    {
        await using CenarioDoParecerDaBanca cenario = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid inscricao = (await cenario.CriarInscricoesAsync(1)).Single();
        string pedido = JsonSerializer.Serialize(new { resultado = "INDEFERIDA", motivoId = cenario.MotivoDesfavoravelId, inscricaoIds = new[] { inscricao } });
        using HttpResponseMessage resposta = await cenario.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        string diagnostico = resposta.StatusCode == HttpStatusCode.OK ? "" : await cenario.DiagnosticoDaInscricaoAsync(inscricao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, $"{corpo}\n{diagnostico}");
        LinhaDaDecisao linha = (await cenario.LerDecisoesAsync()).Should().ContainSingle().Subject;
        linha.InscricaoId.Should().Be(inscricao);
        linha.TextoCifrado.Should().BeNull();
    }

    private static void Conferir(LinhaDaDecisao linha, Guid inscricao, CenarioDoParecerDaBanca cenario, string texto)
    {
        linha.InscricaoId.Should().Be(inscricao);
        linha.Resultado.Should().Be("INDEFERIDA");
        linha.MotivoId.Should().Be(cenario.MotivoDesfavoravelId);
        linha.Autoria.Should().Be(cenario.Conta);
        linha.TextoCifrado.Should().NotBeNullOrEmpty();
        Encoding.UTF8.GetString(linha.TextoCifrado!).Should().NotContain(texto);
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Globalization;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ResumoDosCadastrosDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "resumo-dos-cadastros-da-banca";

    [Fact]
    public async Task Resumir_QuemAvalia_ContaSoOsSeusEMostraAsChamadasDaBanca()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture, limite: 4);
        await leitura.Cenario.NovoCadastroComAsync(await leitura.HabilitarAsync());
        await leitura.Cenario.NovoCadastroAsync();
        await leitura.Cenario.NovoCadastroComAsync(await leitura.DesignarOutraAsync());

        JsonElement resumo = await leitura.CorpoAsync(Resumo, Tipo);

        resumo.GetProperty("minhasEmAnalise").GetInt32().Should().Be(1);
        resumo.GetProperty("podeConduzir").GetBoolean().Should().BeFalse();
        resumo.GetProperty("modalidades").EnumerateArray().Single().GetProperty("codigo").GetString().Should().Be("AC");
        ConferirAsChamadasDaBanca(resumo);
    }

    private static void ConferirAsChamadasDaBanca(JsonElement resumo)
    {
        JsonElement[] chamadas = [.. resumo.GetProperty("chamadas").EnumerateArray()];
        chamadas.Should().HaveCount(3).And.OnlyContain(static chamada =>
            chamada.GetProperty("permiteAssumir").GetBoolean() && chamada.GetProperty("limite").GetInt32() == 4);
        chamadas.Should().OnlyContain(static chamada =>
            chamada.GetProperty("numero").GetInt32() == EncaminhamentosDeTeste.NumeroDaChamadaDeTeste.Valor);
    }

    [Fact]
    public async Task Resumir_EnvioDaChamadaEmAndamento_DizQuandoAAnaliseComecaENaoPermiteAssumir()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        // Ao meio-dia em UTC, o dia é o mesmo em Belém.
        DateTimeOffset fim = new(DateTime.UtcNow.Date.AddDays(3).AddHours(12), TimeSpan.Zero);
        await leitura.Cenario.NovoCadastroAsync(fimDoEnvio: fim);

        JsonElement chamada = (await leitura.CorpoAsync(Resumo, Tipo)).GetProperty("chamadas").EnumerateArray().Single();

        chamada.GetProperty("permiteAssumir").GetBoolean().Should().BeFalse();
        chamada.GetProperty("analiseComecaEm").GetString().Should().Be(
            DateOnly.FromDateTime(fim.UtcDateTime).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Resumir_QuemConduzBancaDeAtribuicaoManual_VeTodasAsChamadasSemPoderAssumir()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture, forma: "MANUAL");
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        await leitura.Cenario.NovoCadastroComAsync(await leitura.DesignarOutraAsync());

        JsonElement resumo = await leitura.CorpoAsync(Resumo, Tipo);

        resumo.GetProperty("podeConduzir").GetBoolean().Should().BeTrue();
        JsonElement chamada = resumo.GetProperty("chamadas").EnumerateArray().Single();
        chamada.GetProperty("permiteAssumir").GetBoolean().Should().BeFalse();
        chamada.GetProperty("limite").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task ListarDesignacoes_QuemConduz_VeQuemEstaEmExercicioEQuantosCadastrosTem()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        DesignacaoNaBanca minha = await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca outra = await leitura.DesignarOutraAsync("Integrante de teste");
        await leitura.Cenario.NovoCadastroComAsync(outra);

        JsonElement designacoes = await leitura.CorpoAsync(Designacoes, "designacao-em-exercicio-na-banca");

        designacoes.EnumerateArray().Select(static pessoa => (pessoa.GetProperty("designacaoId").GetGuid(), pessoa.GetProperty("nome").GetString(),
            pessoa.GetProperty("emAnalise").GetInt32())).Should().BeEquivalentTo(new (Guid, string?, int)[] { (minha.Id, null, 0), (outra.Id, "Integrante de teste", 1) });
    }
}

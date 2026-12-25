namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As bancas da mesma etapa começam a analisar os cadastros de uma chamada no mesmo dia. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class InicioDaAnaliseNasBancasDaEtapaTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Duas bancas da etapa recebem pessoas da mesma chamada e informam o mesmo dia de início da análise")]
    public async Task Resumir_DuasBancasDaEtapa_MesmoDiaDeInicio()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nameof(Resumir_DuasBancasDaEtapa_MesmoDiaDeInicio));
        string[] contas = await DesignarUmaContaPorBancaAsync(cenario);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(2);
        foreach (EnvioAConferir convocado in convocados) await cenario.EncaminharAsync(convocado);

        JsonElement[] chamadas = [
            await ChamadaDoResumoAsync(cenario, convocados[0].ConvocacaoId, cenario.Bancas[0], contas[0]),
            await ChamadaDoResumoAsync(cenario, convocados[0].ConvocacaoId, cenario.Bancas[1], contas[1])];

        chamadas.Select(static chamada => chamada.GetProperty("id").GetGuid()).Distinct().Should().ContainSingle("as duas recebem a mesma chamada");
        chamadas.Select(static chamada => chamada.GetProperty("analiseComecaEm").GetString()).Should().AllBe(DiaSeguinteAoEnvio());
    }

    private static string DiaSeguinteAoEnvio() => DateOnly.FromDateTime(ProcessoComHabilitacaoDeTeste.FimDoEnvio.UtcDateTime)
        .AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<string[]> DesignarUmaContaPorBancaAsync(ConvocadosParaAsBancasDeTeste cenario)
    {
        List<string> contas = [];
        foreach (Guid banca in cenario.Bancas)
        {
            string conta = $"presidencia.ficticia.{Guid.NewGuid():N}";
            await cenario.DesignarAsync(banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta));
            await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, conta, UnidadesDeTeste.Cga.OrigemId,
                [PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo]);
            contas.Add(conta);
        }

        return [.. contas];
    }

    private async Task<JsonElement> ChamadaDoResumoAsync(ConvocadosParaAsBancasDeTeste cenario, Guid convocacao, Guid banca, string conta)
    {
        using HttpResponseMessage resposta = await new PedidosDaIndicacaoDeTeste(fixture)
            .EnviarAsync(HttpMethod.Get, await cenario.RotaDoResumoAsync(convocacao, banca), conta: conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("chamadas").EnumerateArray().Single();
    }
}

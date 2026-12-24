namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static CenarioDaPublicacaoDeChamada;

/// <summary>O aviso, na proposta e na chamada publicada, das análises da fase que não têm banca para as pessoas convocadas.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AvisosSobreAsBancasEndpointTests(CascadingFixture fixture)
{
    private const string Avisos = "avisosSobreAsBancas";
    private const string SemPrevista = "analisesSemBancaPrevista";
    private const string SemPronta = "analisesSemBancaPronta";

    private static readonly string[] CamposDosAvisos = [SemPrevista, SemPronta];
    private static readonly string[] CamposDaAnalise = ["etapaId", "rotulo"];

    [Fact(DisplayName = "A proposta avisa da análise cuja banca não está confirmada, com a etapa e o rótulo apenas")]
    public async Task Get_BancaNaoConfirmada_SemBancaPronta()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComBancaAsync("aviso na proposta");

        using HttpResponseMessage resposta = await cenario.ConsultarAsync("/proposta?numero=1");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        ConferirAvisos(await resposta.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact(DisplayName = "A banca não confirmada não impede publicar; a chamada traz o aviso, também quando a chave se repete")]
    public async Task Post_BancaNaoConfirmada_201ComOMesmoAviso()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComBancaAsync("aviso na publicação");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        string chave = Guid.CreateVersion7().ToString("N");

        using HttpResponseMessage primeira = await cenario.PublicarAsync(pedido, chave);
        using HttpResponseMessage repetida = await cenario.PublicarAsync(pedido, chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        string corpo = await primeira.Content.ReadAsStringAsync();
        (await repetida.Content.ReadAsStringAsync()).Should().Be(corpo);
        ConferirAvisos(JsonSerializer.Deserialize<JsonElement>(corpo));
    }

    [Fact(DisplayName = "Quem consulta a proposta sem ver os dados sensíveis não recebe o aviso sobre as bancas")]
    public async Task Get_SemDadoSensivel_SemOCampo()
    {
        const string Conta = "conta-que-consulta-sem-dado-sensivel";
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComBancaAsync("aviso sem permissão");
        await cenario.ConcederNaUnidadeDaFaseAsync(
            Conta, [.. PermissoesDePublicar.Where(permissao => permissao != "ingresso:dados-sensiveis:consultar")]);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync("/proposta?numero=1", Conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty(Avisos, out _).Should().BeFalse();
    }

    // A pré-análise recebe os convocados sem exigir que a fase declare tipo de decisão nem recurso.
    private Task<CenarioDaPublicacaoDeChamada> CriarComBancaAsync(string nome) => CriarComResultadoAsync(
        fixture, nome,
        [BancasDeTeste.DaFase(TipoDeBanca.PreAnaliseDocumental, ChaveLocal.Criar("pre_analise").Value!, PapelDaBanca.ConfereEPedeReenvio)]);

    private static void ConferirAvisos(JsonElement corpo)
    {
        JsonElement avisos = corpo.GetProperty(Avisos);
        avisos.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(CamposDosAvisos);
        avisos.GetProperty(SemPrevista).GetArrayLength().Should().Be(0);
        JsonElement analise = avisos.GetProperty(SemPronta).EnumerateArray().Should().ContainSingle().Subject;
        analise.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(CamposDaAnalise);
        analise.GetProperty("etapaId").ValueKind.Should().Be(JsonValueKind.Null);
        analise.GetProperty("rotulo").GetString().Should().Be(TipoDeBanca.PreAnaliseDocumental.Rotulo());
    }
}

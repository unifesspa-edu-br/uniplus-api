namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDasRecusasDoDocumentoEDoTipoNoEdital;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusasDosAnexosEDoPeriodoNoEditalEndpointTests;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class RecusasDoEditalPorCriterioEndpointTests(CascadingFixture fixture)
{
    private const string Prefixo = "uniplus.selecao.anexo_do_edital.";
    private const string Quantidade = Prefixo + "quantidade_excedida";
    private const string Finalidade = Prefixo + "finalidade_incompativel";
    private const string NaoEncontrado = Prefixo + "nao_encontrado";
    private const string NomeInvalido = Prefixo + "nome_invalido";
    private const string Repetido = Prefixo + "repetido";
    private const string PeriodoAusente = "uniplus.selecao.processo_seletivo.periodo_inscricao_obrigatorio_sem_fase_de_coleta";
    private const string PeriodoInvalido = "uniplus.selecao.dados_edital.periodo_inscricao_invalido";
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset Fim = new(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3));

    [Fact(DisplayName = "Publicação recusa a finalidade do documento principal como anexo e o início ausente do período")]
    public async Task Publicar_DocumentoPrincipalComoAnexoEInicioAusente_RecusaAmbos()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processo, Guid documento) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Publicar_DocumentoPrincipalComoAnexoEInicioAusente_RecusaAmbos));
        using HttpResponseMessage resposta = await PostPublicacaoAsync(client, processo, Publicacao(documento, [new(documento, "Anexo")], null, Fim));
        await ConferirAsync(resposta, [("anexos[0].documentoId", Finalidade), ("periodoInscricaoInicio", PeriodoAusente)]);
        (await ContarVersoesAsync(api, processo)).Should().Be(0, "a recusa não deixou nada gravado");
    }

    [Fact(DisplayName = "Publicação recusa a quantidade e cada um dos 21 anexos de outro processo")]
    public async Task Publicar_QuantidadeExcedidaEAnexosDeOutroProcesso_RecusaTodos()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processo, Guid documento) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Publicar_QuantidadeExcedidaEAnexosDeOutroProcesso_RecusaTodos));
        (Guid outro, _) = await SemearProcessoSemFaseDeColetaAsync(api, "Outro processo");
        Anexo[] anexos = await SemearAnexosAsync(api, outro, 21);
        using HttpResponseMessage resposta = await PostPublicacaoAsync(client, processo, Publicacao(documento, anexos, Inicio, Fim));
        await ConferirAsync(resposta, RecusasDosAnexosDeOutroProcesso());
        (await ContarVersoesAsync(api, processo)).Should().Be(0, "a recusa não deixou nada gravado");
    }

    [Fact(DisplayName = "Publicação recusa a quantidade de anexos válidos e o período invertido")]
    public async Task Publicar_QuantidadeExcedidaEPeriodoInvertido_RecusaQuantidadeEPeriodo()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processo, Guid documento) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Publicar_QuantidadeExcedidaEPeriodoInvertido_RecusaQuantidadeEPeriodo));
        Anexo[] anexos = await SemearAnexosAsync(api, processo, 21);
        using HttpResponseMessage resposta = await PostPublicacaoAsync(client, processo, Publicacao(documento, anexos, Fim, Inicio));
        await ConferirAsync(resposta, [("anexos", Quantidade), ("periodoInscricaoFim", PeriodoInvalido)]);
        (await ContarVersoesAsync(api, processo)).Should().Be(0, "a recusa não deixou nada gravado");
    }

    [Fact(DisplayName = "Retificação recusa quantidade, nome inválido, documento repetido e período invertido nessa ordem")]
    public async Task Retificar_QuantidadeNomeRepeticaoEPeriodo_RecusaNaOrdem()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processo, Guid documento) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Retificar_QuantidadeNomeRepeticaoEPeriodo_RecusaNaOrdem));
        using HttpResponseMessage abertura = await PostPublicarAsync(client, processo, documento, MakeIdempotencyKey(), comPeriodoDeInscricao: true);
        abertura.StatusCode.Should().Be(HttpStatusCode.NoContent, await abertura.Content.ReadAsStringAsync());
        Anexo[] anexos = await SemearAnexosAsync(api, processo, 20);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processo, Retificacao(documento, ComNomeInvalidoERepeticao(anexos)));
        await ConferirAsync(resposta, [("anexos", Quantidade), ("anexos[1].nome", NomeInvalido), ("anexos", Repetido), ("periodoInscricaoFim", PeriodoInvalido)]);
        (await ContarVersoesAsync(api, processo)).Should().Be(1, "a recusa não deixou nada gravado");
    }

    private static object Publicacao(Guid documentoEditalId, Anexo[] anexos, DateTimeOffset? inicio, DateTimeOffset fim) => new
    {
        numero = "001/2026",
        documentoEditalId,
        periodoInscricaoInicio = inicio,
        periodoInscricaoFim = fim,
        anexos,
        ato = AtoDoEdital(),
    };

    private static object Retificacao(Guid documentoEditalId, Anexo[] anexos) => new
    {
        motivo = "Correção do prazo de inscrição",
        numero = "001/2026-R1",
        documentoEditalId,
        periodoInscricaoInicio = Fim,
        periodoInscricaoFim = Inicio,
        anexos,
        ato = AtoDoEdital(),
    };

    private static async Task<Anexo[]> SemearAnexosAsync(CascadingApiFactory api, Guid processo, int quantidade)
    {
        List<Anexo> anexos = [];
        for (int i = 0; i < quantidade; i++)
        {
            anexos.Add(new Anexo(await SemearAnexoConfirmadoAsync(api, processo), $"Anexo {i}"));
        }

        return [.. anexos];
    }

    private static Anexo[] ComNomeInvalidoERepeticao(Anexo[] anexos)
    {
        anexos[1] = anexos[1] with { Nome = "a/b" };
        return [.. anexos, new Anexo(anexos[0].DocumentoId, "Documento repetido")];
    }

    private static (string Campo, string Codigo)[] RecusasDosAnexosDeOutroProcesso() =>
        [("anexos", Quantidade), .. Enumerable.Range(0, 21).Select(i => ($"anexos[{i}].documentoId", NaoEncontrado))];

    private static async Task ConferirAsync(HttpResponseMessage resposta, (string Campo, string Codigo)[] esperadas)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().Be(esperadas[0].Codigo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString()!, e.GetProperty("code").GetString()!))
            .Should().Equal(esperadas);
    }

    private sealed record Anexo(Guid DocumentoId, string Nome);
}

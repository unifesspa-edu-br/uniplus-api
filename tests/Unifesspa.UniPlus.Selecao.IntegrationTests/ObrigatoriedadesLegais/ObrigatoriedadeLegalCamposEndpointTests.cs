namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ObrigatoriedadesLegais;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.Kernel.Domain;

/// <summary>
/// A validação dos campos da regra legal é do domínio: cada violação sai com o código de domínio e o campo em
/// <c>errors[]</c>, todas juntas, e um campo ausente é violação 422, não erro de leitura do corpo.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ObrigatoriedadeLegalCamposEndpointTests : ObrigatoriedadeLegalAdminTestBase
{
    private const string Url = "/api/selecao/admin/obrigatoriedades-legais";

    public ObrigatoriedadeLegalCamposEndpointTests(CascadingFixture fixture)
        : base(fixture)
    {
    }

    public static TheoryData<string, object?, string, string> CamposDeTexto() => new()
    {
        { "regraCodigo", null, "uniplus.selecao.obrigatoriedade_legal.regra_codigo_obrigatorio", "regraCodigo" },
        { "regraCodigo", new string('a', 129), "uniplus.selecao.obrigatoriedade_legal.regra_codigo_invalido", "regraCodigo" },
        { "baseLegal", null, "uniplus.selecao.obrigatoriedade_legal.base_legal_obrigatoria", "baseLegal" },
        { "baseLegal", new string('a', 501), "uniplus.selecao.obrigatoriedade_legal.base_legal_invalida", "baseLegal" },
        { "descricaoHumana", null, "uniplus.selecao.obrigatoriedade_legal.descricao_humana_obrigatoria", "descricaoHumana" },
        { "descricaoHumana", new string('a', 1001), "uniplus.selecao.obrigatoriedade_legal.descricao_humana_invalida", "descricaoHumana" },
    };

    public static TheoryData<string, object?, string, string> CamposDeTipoEVigencia() => new()
    {
        { "tipoProcessoCodigo", null, "uniplus.selecao.obrigatoriedade_legal.tipo_processo_codigo_obrigatorio", "tipoProcessoCodigo" },
        { "tipoProcessoCodigo", new string('A', 81), "uniplus.selecao.obrigatoriedade_legal.tipo_processo_codigo_invalido", "tipoProcessoCodigo" },
        { "categoria", "nenhuma", "uniplus.selecao.obrigatoriedade_legal.categoria_invalida", "categoria" },
        { "atoNormativoUrl", new string('a', 1001), "uniplus.selecao.obrigatoriedade_legal.ato_normativo_url_invalido", "atoNormativoUrl" },
        { "portariaInternaCodigo", new string('a', 129), "uniplus.selecao.obrigatoriedade_legal.portaria_interna_codigo_invalido", "portariaInternaCodigo" },
        { "vigenciaInicio", null, "uniplus.selecao.obrigatoriedade_legal.vigencia_inicio_obrigatorio", "vigenciaInicio" },
        { "vigenciaFim", "2026-01-01", "uniplus.selecao.obrigatoriedade_legal.vigencia_invalida", "vigenciaFim" },
        { "predicado", null, "uniplus.selecao.obrigatoriedade_legal.predicado_obrigatorio", "predicado" },
    };

    [Theory(DisplayName = "POST com campo inválido devolve 422 com o código de domínio e o campo em errors")]
    [MemberData(nameof(CamposDeTexto))]
    [MemberData(nameof(CamposDeTipoEVigencia))]
    public async Task Criar_CampoInvalido_Retorna422ComCodigoDeDominio(string campo, object? valor, string codigo, string campoDoErro)
    {
        using HttpClient client = await ClienteComConcessaoAsync();

        HttpResponseMessage response = await PostAsync(client, Url, PayloadValido(campo, valor));

        string corpo = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument doc = JsonDocument.Parse(corpo);
        doc.RootElement.GetProperty("type").GetString().Should().EndWith(codigo);
        doc.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().Contain(campoDoErro);
    }

    [Theory(DisplayName = "PUT com campo inválido devolve 422 com o código de domínio e o aviso de inexistência")]
    [MemberData(nameof(CamposDeTexto))]
    [MemberData(nameof(CamposDeTipoEVigencia))]
    public async Task Atualizar_CampoInvalido_Retorna422ComCodigoDeDominio(string campo, object? valor, string codigo, string campoDoErro)
    {
        using HttpClient client = await ClienteComConcessaoAsync();

        HttpResponseMessage response = await PutAsync(client, $"{Url}/{Guid.Empty}", PayloadValido(campo, valor));

        string corpo = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument doc = JsonDocument.Parse(corpo);
        doc.RootElement.GetProperty("code").GetString().Should().Be(codigo);
        doc.RootElement.GetProperty("type").GetString().Should().EndWith(codigo);
        JsonElement[] erros = doc.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        ConferirCampoEAviso(erros, campoDoErro, codigo);
    }

    private static void ConferirCampoEAviso(JsonElement[] erros, string campoDoErro, string codigo)
    {
        erros.Should().HaveCount(2);
        erros[0].GetProperty("field").GetString().Should().Be(campoDoErro);
        erros[0].GetProperty("code").GetString().Should().Be(codigo);
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
        erros[1].GetProperty("code").GetString().Should().Be("uniplus.selecao.obrigatoriedade_legal.nao_encontrada");
    }

    [Theory(DisplayName = "POST com campo omitido do corpo devolve 422, não erro de leitura")]
    [InlineData("regraCodigo", "regra_codigo_obrigatorio")]
    [InlineData("predicado", "predicado_obrigatorio")]
    [InlineData("vigenciaInicio", "vigencia_inicio_obrigatorio")]
    public async Task Criar_CampoOmitido_Retorna422(string campo, string codigo)
    {
        using HttpClient client = await ClienteComConcessaoAsync();
        Dictionary<string, object?> payload = PayloadValido("id", Guid.Empty);
        payload.Remove(campo);

        HttpResponseMessage response = await PostAsync(client, Url, payload);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await response.Content.ReadAsStringAsync());
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("type").GetString().Should().EndWith($"uniplus.selecao.obrigatoriedade_legal.{codigo}");
    }

    [Fact(DisplayName = "POST com vários campos inválidos devolve todas as violações em errors")]
    public async Task Criar_VariosCamposInvalidos_AcumulaEmErrors()
    {
        using HttpClient client = await ClienteComConcessaoAsync();
        Dictionary<string, object?> payload = PayloadValido("regraCodigo", null);
        payload["descricaoHumana"] = null;
        payload["tipoProcessoCodigo"] = "";

        HttpResponseMessage response = await PostAsync(client, Url, payload);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().BeEquivalentTo("tipoProcessoCodigo", "regraCodigo", "descricaoHumana");
    }

    [Fact(DisplayName = "PUT com Id vazio e campos válidos devolve 404 de regra não encontrada")]
    public async Task Atualizar_IdVazio_Retorna404()
    {
        using HttpClient client = await ClienteComConcessaoAsync();

        HttpResponseMessage response = await PutAsync(client, $"{Url}/{Guid.Empty}", PayloadValido("id", Guid.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "PUT confere referência do predicado mesmo com outro campo inválido")]
    public async Task Atualizar_CampoInvalidoEPredicadoComReferenciaAusente_Acumula()
    {
        using HttpClient client = await ClienteComConcessaoAsync();
        Dictionary<string, object?> payload = PayloadValido("categoria", "nenhuma");
        payload["predicado"] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["$tipo"] = "etapaObrigatoria",
            ["tipoEtapaCodigo"] = "TIPO_INEXISTENTE",
        };
        HttpResponseMessage response = await PutAsync(client, $"{Url}/{Guid.Empty}", payload);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.obrigatoriedade_legal.categoria_invalida");
        JsonElement[] erros = doc.RootElement.GetProperty("errors").EnumerateArray().ToArray();
        ConferirCategoriaReferenciaEAviso(erros);
    }

    private static void ConferirCategoriaReferenciaEAviso(JsonElement[] erros)
    {
        erros.Select(e => e.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null)
            .Should().Equal("categoria", "predicado.tipoEtapaCodigo", null);
        erros[2].TryGetProperty("field", out _).Should().BeFalse();
        erros.Select(e => e.GetProperty("code").GetString()).Should().Equal(
            "uniplus.selecao.obrigatoriedade_legal.categoria_invalida",
            "uniplus.selecao.obrigatoriedade_legal.tipo_etapa_nao_encontrado_ou_inativo",
            "uniplus.selecao.obrigatoriedade_legal.nao_encontrada");
    }

    private static Dictionary<string, object?> PayloadValido(string campo, object? valor)
    {
        Dictionary<string, object?> payload = CamposDoTexto();
        foreach (KeyValuePair<string, object?> item in CamposDaVigencia())
        {
            payload[item.Key] = item.Value;
        }

        payload[campo] = valor;
        return payload;
    }

    private static Dictionary<string, object?> CamposDoTexto() => new(StringComparer.Ordinal)
    {
        ["tipoProcessoCodigo"] = TodosOsTiposDeProcesso.Codigo,
        ["categoria"] = "OUTROS",
        ["regraCodigo"] = UniqueRegraCodigo(),
        ["predicado"] = PredicadoConcorrenciaDupla,
        ["descricaoHumana"] = "Descrição da regra",
        ["baseLegal"] = "Lei 12.711/2012",
    };

    private static Dictionary<string, object?> CamposDaVigencia() => new(StringComparer.Ordinal)
    {
        ["id"] = Guid.Empty,
        ["vigenciaInicio"] = "2026-06-01",
        ["vigenciaFim"] = null,
        ["atoNormativoUrl"] = null,
        ["portariaInternaCodigo"] = null,
    };
}

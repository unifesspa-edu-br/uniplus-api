namespace Unifesspa.UniPlus.OrganizacaoInstitucional.IntegrationTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.OrganizacaoInstitucional.IntegrationTests.Infrastructure;

/// <summary>
/// Lê o documento <c>/openapi/organizacao.json</c> e confere, em cada pedido de criar e de atualizar Instituição e Unidade,
/// o que o contrato diz de cada campo: o que a API recusa ausente consta em <c>required</c> e não aceita nulo; o que a API
/// aceita ausente não consta em <c>required</c>.
/// </summary>
public sealed class CamposDoPedidoNoContratoTests : IClassFixture<OrganizacaoApiFactory>
{
    private const string RotaDaEspecificacao = "/openapi/organizacao.json";

    private static readonly string[] PedidosDeInstituicao = ["CriarInstituicaoCommand", "AtualizarInstituicaoCommand"];
    private static readonly string[] PedidosDeUnidade = ["CriarUnidadeCommand", "AtualizarUnidadeCommand"];

    private static readonly string[] RecusadosDaInstituicao =
        ["categoriaAdministrativa", "codigoEmec", "nome", "organizacaoAcademica", "sigla"];

    private static readonly string[] AceitosDaInstituicao =
    [
        "atoCredenciamento", "atoRecredenciamento", "cidadeCodigoIbge", "cidadeNome", "cidadeUf", "cnpj",
        "codigoMantenedoraEmec", "conceitoInstitucional", "endereco", "igc", "mantenedora", "situacao", "unidadeRaizId", "website",
    ];

    private static readonly string[] RecusadosDaUnidade = ["codigo", "nome", "sigla", "slug", "tipo"];

    private static readonly string[] AceitosDaUnidade = ["alias", "unidadeSuperiorId", "vigenciaFim"];

    private readonly OrganizacaoApiFactory _factory;

    public CamposDoPedidoNoContratoTests(OrganizacaoApiFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<string, string> CamposRecusados =>
        Combinar(PedidosDeInstituicao, RecusadosDaInstituicao, PedidosDeUnidade, RecusadosDaUnidade);

    public static TheoryData<string, string> CamposAceitos =>
        Combinar(PedidosDeInstituicao, AceitosDaInstituicao, PedidosDeUnidade, AceitosDaUnidade);

    [Theory(DisplayName = "O campo que a API recusa ausente consta em required e não oferece a alternativa nulo")]
    [MemberData(nameof(CamposRecusados))]
    public async Task CampoRecusado_ConstaEmRequiredESemNulo(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, pedido);

        ObrigatoriosDe(schema).Should().Contain(campo);
        AceitaNulo(schema.GetProperty("properties").GetProperty(campo)).Should().BeFalse();
    }

    [Theory(DisplayName = "O campo que a API aceita ausente não consta em required")]
    [MemberData(nameof(CamposAceitos))]
    public async Task CampoAceito_NaoConstaEmRequired(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, pedido);

        schema.GetProperty("properties").TryGetProperty(campo, out _).Should().BeTrue();
        ObrigatoriosDe(schema).Should().NotContain(campo);
    }

    private static TheoryData<string, string> Combinar(
        string[] pedidosA, string[] camposA, string[] pedidosB, string[] camposB)
    {
        TheoryData<string, string> dados = [];
        foreach ((string[] pedidos, string[] campos) in new[] { (pedidosA, camposA), (pedidosB, camposB) })
        {
            foreach (string pedido in pedidos)
            {
                foreach (string campo in campos)
                {
                    dados.Add(pedido, campo);
                }
            }
        }

        return dados;
    }

    private async Task<JsonDocument> ObterEspecificacaoAsync()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri(RotaDaEspecificacao, UriKind.Relative));
        response.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static JsonElement SchemaDe(JsonDocument especificacao, string pedido) =>
        especificacao.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(pedido);

    private static IEnumerable<string?> ObrigatoriosDe(JsonElement schema) =>
        schema.TryGetProperty("required", out JsonElement obrigatorios)
            ? obrigatorios.EnumerateArray().Select(campo => campo.GetString())
            : [];

    private static bool AceitaNulo(JsonElement campo) =>
        TipoNulo(campo)
        || Alternativas(campo, "oneOf").Concat(Alternativas(campo, "anyOf")).Any(AceitaNulo);

    private static bool TipoNulo(JsonElement campo)
    {
        if (!campo.TryGetProperty("type", out JsonElement tipo))
        {
            return false;
        }

        return tipo.ValueKind == JsonValueKind.Array
            ? tipo.EnumerateArray().Any(item => item.GetString() == "null")
            : tipo.GetString() == "null";
    }

    private static JsonElement[] Alternativas(JsonElement campo, string palavra) =>
        campo.TryGetProperty(palavra, out JsonElement alternativas) ? [.. alternativas.EnumerateArray()] : [];
}

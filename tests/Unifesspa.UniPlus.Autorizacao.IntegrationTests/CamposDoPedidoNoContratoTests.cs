namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;

/// <summary>
/// Lê o documento <c>/openapi/autorizacao.json</c> e confere, em cada pedido, o que o contrato diz de cada campo: o que a API
/// recusa ausente consta em <c>required</c> e não aceita nulo; o que a API aceita ausente não consta em <c>required</c>; o que
/// tem sentido de negócio quando nulo continua como estava.
/// </summary>
public sealed class CamposDoPedidoNoContratoTests : IClassFixture<AutorizacaoApiFactory>
{
    private const string RotaDaEspecificacao = "/openapi/autorizacao.json";

    private static readonly Dictionary<string, string[]> Recusados = new()
    {
        ["AprovarEtapaDaVersaoRequest"] = ["etapa"],
        ["AtenderProvidenciaRequest"] = ["motivo", "confirmacaoEmail"],
        ["CancelarVersaoDoPerfilRequest"] = ["motivo"],
        ["ConfirmarAnexoDoPedidoRequest"] = ["etag"],
        ["ConfirmarDocumentoDaInstalacaoRequest"] = ["etag"],
        ["ConfirmarDocumentoDaVersaoRequest"] = ["etag"],
        ["ConfirmarInstalacaoRequest"] = ["codigo"],
        ["CriarPedidoDeConcessaoRequest"] = ["justificativa"],
        ["DadosDaVersaoRequest"] = ["descricao", "nome", "permissoes", "protocolo"],
        ["DecidirEtapaDaProtecaoRequest"] = ["decisoes"],
        ["DecidirReclassificacaoRequest"] = ["etapa", "resultado"],
        ["DecidirRetidaRequest"] = ["decisao"],
        ["DecisaoDaMigracaoRequest"] = ["decisao"],
        ["EncerrarRevisaoRequest"] = ["motivo"],
        ["IdentidadeInformadaDto"] = ["contaId", "email", "emissor"],
        ["IniciarInstalacaoRequest"] = ["numeroDoDocumento"],
        ["MotivoDaContencaoRequest"] = ["motivo"],
        ["ProporVersaoRequest"] = ["descricao", "nome", "permissoes", "protocolo"],
        ["PublicarVersaoDoTermoRequest"] = ["ato", "texto", "exigeNovoAceiteDeQuemJaTemAcesso"],
        ["RecusarEtapaDaVersaoRequest"] = ["etapa", "motivo"],
        ["RecusarPedidoDeConcessaoRequest"] = ["motivo"],
        ["RemoverPermissoesRequest"] = ["motivo", "permissoes"],
        ["ResponderProvidenciaRequest"] = ["motivo"],
        ["RetomadaDaSuspensaoRequest"] = ["etapa", "motivo"],
        ["RevogarConcessaoRequest"] = ["confirmacaoEmail", "motivo"],
        ["RevogarItemDaRevisaoRequest"] = ["motivo"],
        ["SolicitarProvidenciaRequest"] = ["fundamento", "tipo"],
    };

    private static readonly Dictionary<string, string[]> Aceitos = new()
    {
        ["CriarPedidoDeConcessaoRequest"] = ["beneficiarioEmail", "unidadeId"],
        ["DecidirReclassificacaoRequest"] = ["concessoes", "motivo"],
        ["EnviarDecisoesDaRevisaoRequest"] = ["decisoes"],
        ["ProporVersaoRequest"] = ["categoriaDaRemocao", "motivoDaRemocao"],
        ["RemoverPermissoesRequest"] = ["categoria"],
    };

    private readonly AutorizacaoApiFactory _factory;

    public CamposDoPedidoNoContratoTests(AutorizacaoApiFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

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

    [Fact(DisplayName = "A versão vigente esperada do termo, em que nulo quer dizer que não havia nenhuma, continua obrigatória e aceitando nulo")]
    public async Task VersaoVigenteEsperada_ContinuaObrigatoriaEAceitandoNulo()
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, "PublicarVersaoDoTermoRequest");

        ObrigatoriosDe(schema).Should().Contain("versaoVigenteEsperadaId");
        AceitaNulo(schema.GetProperty("properties").GetProperty("versaoVigenteEsperadaId")).Should().BeTrue();
    }

    private static TheoryData<string, string> Combinar(Dictionary<string, string[]> camposPorPedido)
    {
        TheoryData<string, string> dados = [];
        foreach ((string pedido, string[] campos) in camposPorPedido)
        {
            foreach (string campo in campos)
            {
                dados.Add(pedido, campo);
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

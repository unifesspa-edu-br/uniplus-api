namespace Unifesspa.UniPlus.Selecao.IntegrationTests;

using System.Text.Json;

using Outbox.Cascading;

using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Lê o documento <c>/openapi/selecao.json</c> e confere, em cada pedido de formulário que a Seleção e a Configuração
/// compartilham, o que o contrato diz de cada campo: o que a API recusa ausente consta em <c>required</c> e não aceita nulo; o
/// que a API aceita ausente não consta em <c>required</c>.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CamposDoFormularioNoContratoTests
{
    private const string RotaDaEspecificacao = "/openapi/selecao.json";

    private readonly CascadingFixture _fixture;

    public CamposDoFormularioNoContratoTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    public static TheoryData<string, string> CamposRecusados => CamposDoFormularioNoContrato.CamposRecusados;

    public static TheoryData<string, string> CamposAceitos => CamposDoFormularioNoContrato.CamposAceitos;

    [Theory(DisplayName = "O campo do formulário que a API recusa ausente consta em required e não oferece a alternativa nulo")]
    [MemberData(nameof(CamposRecusados))]
    public async Task CampoRecusado_ConstaEmRequiredESemNulo(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();

        CamposDoFormularioNoContrato.ConferirRecusado(especificacao.RootElement, pedido, campo);
    }

    [Theory(DisplayName = "O campo do formulário que a API aceita ausente não consta em required")]
    [MemberData(nameof(CamposAceitos))]
    public async Task CampoAceito_NaoConstaEmRequired(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();

        CamposDoFormularioNoContrato.ConferirAceito(especificacao.RootElement, pedido, campo);
    }

    private async Task<JsonDocument> ObterEspecificacaoAsync()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri(RotaDaEspecificacao, UriKind.Relative));
        response.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}

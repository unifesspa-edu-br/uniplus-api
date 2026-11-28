namespace Unifesspa.UniPlus.Configuracao.IntegrationTests;

using System.Text.Json;

using Infrastructure;

using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Lê o documento <c>/openapi/configuracao.json</c> e confere, em cada pedido de formulário que a Configuração e a Seleção
/// compartilham, o que o contrato diz de cada campo: o que a API recusa ausente consta em <c>required</c> e não aceita nulo; o
/// que a API aceita ausente não consta em <c>required</c>.
/// </summary>
public sealed class CamposDoFormularioNoContratoTests : IClassFixture<ConfiguracaoApiFactory>
{
    private const string RotaDaEspecificacao = "/openapi/configuracao.json";

    private readonly ConfiguracaoApiFactory _factory;

    public CamposDoFormularioNoContratoTests(ConfiguracaoApiFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<string, string> CamposRecusados => CamposDoFormularioNoContrato.CamposRecusados;

    public static TheoryData<string, string> CamposAceitos => CamposDoFormularioNoContrato.CamposAceitos;

    public static TheoryData<string, string> CamposRecusadosDaOcorrencia => CamposDoFormularioNoContrato.CamposRecusadosSoNaConfiguracao;

    public static TheoryData<string, string> CamposAceitosDaOcorrencia => CamposDoFormularioNoContrato.CamposAceitosSoNaConfiguracao;

    [Theory(DisplayName = "O campo do formulário que a API recusa ausente consta em required e não oferece a alternativa nulo")]
    [MemberData(nameof(CamposRecusados))]
    [MemberData(nameof(CamposRecusadosDaOcorrencia))]
    public async Task CampoRecusado_ConstaEmRequiredESemNulo(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();

        CamposDoFormularioNoContrato.ConferirRecusado(especificacao.RootElement, pedido, campo);
    }

    [Theory(DisplayName = "O campo do formulário que a API aceita ausente não consta em required")]
    [MemberData(nameof(CamposAceitos))]
    [MemberData(nameof(CamposAceitosDaOcorrencia))]
    public async Task CampoAceito_NaoConstaEmRequired(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();

        CamposDoFormularioNoContrato.ConferirAceito(especificacao.RootElement, pedido, campo);
    }

    private async Task<JsonDocument> ObterEspecificacaoAsync()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri(RotaDaEspecificacao, UriKind.Relative));
        response.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}

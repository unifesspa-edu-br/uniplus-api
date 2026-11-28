namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Providencias;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// A concessão do pedido de providência: ausente ou nula é recusada como campo obrigatório, junto do tipo e do fundamento
/// inválidos, sem procurar a concessão; a informada que não existe segue 404.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class ConcessaoObrigatoriaNaProvidenciaEndpointTests : ProvidenciaEndpointTestBase
{
    public ConcessaoObrigatoriaNaProvidenciaEndpointTests(AutorizacaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "Solicitar providência sem a concessão, omitida ou nula, é recusado como obrigatório")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Solicitar_ConcessaoAusente_RecusaObrigatorio(bool omitida)
    {
        using HttpClient cecilia = await ClienteDoGestorDeProtecaoDeDadosAsync();

        using HttpResponseMessage resposta = await EnviarAsync(cecilia, HttpMethod.Post, RotaDasProvidencias, Corpo(omitida, "RETIRADA", Fundamento));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "concessaoId");
    }

    [Fact(DisplayName = "Solicitar providência sem a concessão e com o tipo e o fundamento inválidos devolve as três recusas juntas")]
    public async Task Solicitar_ConcessaoAusenteETextosInvalidos_Acumula()
    {
        using HttpClient cecilia = await ClienteDoGestorDeProtecaoDeDadosAsync();

        using HttpResponseMessage resposta = await EnviarAsync(cecilia, HttpMethod.Post, RotaDasProvidencias, Corpo(true, "SUSPENSAO", null));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("concessaoId").And.Contain("tipo").And.Contain("fundamento");
    }

    [Fact(DisplayName = "Solicitar providência com a concessão informada que não existe segue 404")]
    public async Task Solicitar_ConcessaoInexistente_Segue404()
    {
        using HttpClient cecilia = await ClienteDoGestorDeProtecaoDeDadosAsync();

        await ConferirRecusaAsync(
            await SolicitarAsync(cecilia, Guid.NewGuid()), HttpStatusCode.NotFound, "uniplus.autorizacao.concessao.nao_encontrada");
    }

    [Fact(DisplayName = "Quem não tem permissão de solicitar recebe 403 antes da conferência do corpo")]
    public async Task Solicitar_SemPermissao_RecusaAntesDaConferencia()
    {
        using HttpClient semPermissao = await ClienteComPermissoesAsync(Pessoa("marlene.martins"), "autorizacao:permissoes:consultar-catalogo");

        using HttpResponseMessage resposta = await EnviarAsync(semPermissao, HttpMethod.Post, RotaDasProvidencias, Corpo(true, "RETIRADA", Fundamento));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static Dictionary<string, object?> Corpo(bool concessaoOmitida, string? tipo, string? fundamento)
    {
        Dictionary<string, object?> corpo = new() { ["tipo"] = tipo, ["fundamento"] = fundamento };
        if (!concessaoOmitida)
        {
            corpo["concessaoId"] = null;
        }

        return corpo;
    }
}

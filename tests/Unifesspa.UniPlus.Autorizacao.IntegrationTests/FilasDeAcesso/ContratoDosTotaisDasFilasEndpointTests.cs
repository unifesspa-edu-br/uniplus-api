namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.FilasDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Paginacao;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Providencias;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;

[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class ContratoDosTotaisDasFilasEndpointTests : ProvidenciaEndpointTestBase, IAsyncLifetime
{
    private const string RotaDosTotais = "/api/autorizacao/filas-de-acesso/totais";
    private readonly ApoioDosCursoresDeAutorizacao _apoio;

    public ContratoDosTotaisDasFilasEndpointTests(AutorizacaoEndpointFixture fixture) : base(fixture) =>
        _apoio = new ApoioDosCursoresDeAutorizacao(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _apoio.RemoverSemeadosAsync();

    [Fact(DisplayName = "Token sem identidade completa recebe 401 nos totais")]
    public async Task Totais_IdentidadeIncompleta_Retorna401()
    {
        using HttpClient cliente = _apoio.Cliente("totais.identidade.incompleta");
        cliente.DefaultRequestHeaders.Add(TestAuthHandler.SemJtiHeader, "true");

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Quem só solicita providência recebe o total dessa fila e nulo nas filas de pedidos")]
    public async Task Totais_SomentePermissaoDeSolicitarProvidencia_RetornaApenasProvidencias()
    {
        using HttpClient cliente = await _apoio.ClienteDeGovernancaAsync(
            "totais.solicitante.exemplo", TipoDeGovernanca.GestorDeProtecaoDeDados);

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));
        JsonElement totais = await CorpoAsync(resposta, HttpStatusCode.OK);

        totais.GetProperty("providencias").ValueKind.Should().Be(JsonValueKind.Number);
        totais.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
        totais.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "Total de providências corresponde a todas as páginas abertas e exclui a prejudicada")]
    public async Task Totais_ProvidenciasAbertasPaginadas_IgualaListagemEExcluiPrejudicada()
    {
        await _apoio.SemearProvidenciasAsync(3);
        (Guid concessao, Guid prejudicada) = await ProvidenciaAbertaAsync();
        using HttpClient gestor = await ClienteDoGestorAsync(Diogo);
        using HttpResponseMessage revogacao = await RevogarAsync(gestor, concessao);
        revogacao.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage resposta = await gestor.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));
        JsonElement totais = await CorpoAsync(resposta, HttpStatusCode.OK);
        using ConsultaPaginada listagem = new(gestor, RotaDasProvidencias);
        await listagem.ProximoAsync("situacao=ABERTA");
        IReadOnlyList<Guid> abertas = await listagem.PercorrerAsync("situacao=ABERTA", 2);

        abertas.Should().NotContain(prejudicada);
        totais.GetProperty("providencias").GetInt64().Should().Be(abertas.Count);
    }
}

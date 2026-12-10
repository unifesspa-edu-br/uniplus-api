namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.FilasDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Concessoes;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Paginacao;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Providencias;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>Os totais contam todas as ocorrências elegíveis, respeitam o acesso individual e não registram leitura dos itens.</summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class TotaisDasFilasDeAcessoEndpointTests : ProvidenciaEndpointTestBase, IAsyncLifetime
{
    private const string RotaDosTotais = "/api/autorizacao/filas-de-acesso/totais";
    private readonly ApoioDosCursoresDeAutorizacao _apoio;

    public TotaisDasFilasDeAcessoEndpointTests(AutorizacaoEndpointFixture fixture) : base(fixture) =>
        _apoio = new ApoioDosCursoresDeAutorizacao(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _apoio.RemoverSemeadosAsync();

    [Fact(DisplayName = "Os totais incluem todas as páginas das filas acessíveis e deixam nula a fila sem acesso")]
    public async Task Totais_FilasComMaisDeUmaPagina_ContamTodaAConsulta()
    {
        using HttpClient gestor = await _apoio.ClienteDeGovernancaAsync("totais.gestor", TipoDeGovernanca.GestorDeAcessos);
        using HttpClient representante = await _apoio.ClienteDeGovernancaAsync("totais.representante", TipoDeGovernanca.RepresentanteDoControlador);
        (long gestorAntes, long representanteAntes) = await TotaisExistentesAsync(gestor, representante);
        await SemearFilasComVariasPaginasAsync();
        await ConferirTotaisDasFilasAsync(gestor, representante, gestorAntes + 25, representanteAntes + 23);
    }

    [Fact(DisplayName = "Fila acessível retorna número e fila sem acesso retorna nulo")]
    public async Task Totais_FilaAcessivelEUsuarioSemAcesso_DistingueNumeroDeNulo()
    {
        using HttpClient gestor = await _apoio.ClienteDeGovernancaAsync("totais.sem-fila", TipoDeGovernanca.GestorDeAcessos);
        using HttpClient pessoa = Cliente(Pessoa("total.sem-acesso"));

        using JsonDocument totaisGestor = await TotaisAsync(gestor);
        using JsonDocument totaisPessoa = await TotaisAsync(pessoa);

        totaisGestor.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Number);
        totaisGestor.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
        totaisPessoa.RootElement.GetProperty("providencias").ValueKind.Should().Be(JsonValueKind.Null);
        totaisPessoa.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
        totaisPessoa.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "Providência prejudicada não conta como aberta sem registrar leitura da ocorrência")]
    public async Task Totais_ProvidenciaPrejudicada_NaoContaComoAbertaNemRegistraLeituraDoItem()
    {
        using HttpClient gestor = await ClienteDoGestorAsync(Diogo);
        long antes = await TotalAsync(gestor, "providencias");
        (Guid concessao, _) = await ProvidenciaAbertaAsync();
        using JsonDocument totaisAbertos = await TotaisAsync(gestor);
        totaisAbertos.RootElement.GetProperty("providencias").GetInt64().Should().Be(antes + 1);

        using HttpResponseMessage revogacao = await RevogarAsync(gestor, concessao);
        revogacao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        int leiturasAntes = LeiturasDeOcorrencias;

        using JsonDocument totais = await TotaisAsync(gestor);

        totais.RootElement.GetProperty("providencias").GetInt64().Should().Be(antes);
        LeiturasDeOcorrencias.Should().Be(leiturasAntes);
    }

    private static async Task<JsonDocument> TotaisAsync(HttpClient cliente)
    {
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(RotaDosTotais, UriKind.Relative));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonDocument.Parse(corpo);
    }

    private static async Task<long> TotalAsync(HttpClient cliente, string campo)
    {
        using JsonDocument totais = await TotaisAsync(cliente);
        return totais.RootElement.GetProperty(campo).GetInt64();
    }

    private static async Task<(long Gestor, long Representante)> TotaisExistentesAsync(HttpClient gestor, HttpClient representante) =>
        (await TotalAsync(gestor, "gestaoDeAcessos"), await TotalAsync(representante, "representanteDoControlador"));

    private async Task SemearFilasComVariasPaginasAsync()
    {
        await _apoio.SemearPedidosParaSiMesmaAsync("total.gestor", 25);
        await _apoio.SemearPedidosParaSiMesmaAsync("total.representante", 23);
        await _apoio.AguardarAProtecaoDeDadosAsync("total.representante");
    }

    private static async Task ConferirTotaisDasFilasAsync(
        HttpClient gestor, HttpClient representante, long esperadoDoGestor, long esperadoDoRepresentante)
    {
        using JsonDocument totaisDoGestor = await TotaisAsync(gestor);
        using JsonDocument totaisDoRepresentante = await TotaisAsync(representante);
        totaisDoGestor.RootElement.GetProperty("gestaoDeAcessos").GetInt64().Should().Be(esperadoDoGestor);
        totaisDoGestor.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
        totaisDoRepresentante.RootElement.GetProperty("representanteDoControlador").GetInt64().Should().Be(esperadoDoRepresentante);
        totaisDoRepresentante.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private int LeiturasDeOcorrencias => Fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>()
        .Registrados.Count(static registro => registro.ResourceTipo is "providencia-sobre-concessao" or "pedido-de-concessao");
}

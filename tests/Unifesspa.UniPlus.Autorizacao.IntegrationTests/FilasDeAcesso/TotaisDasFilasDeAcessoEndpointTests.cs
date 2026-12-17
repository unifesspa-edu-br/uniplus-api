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
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;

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
        (IReadOnlyList<Guid> aguardandoGestor, IReadOnlyList<Guid> aguardandoProtecao) = await SemearFilasComVariasPaginasAsync();
        Guid cancelado = await CriarPedidoCanceladoAsync();
        await ConferirTotaisPaginadosAsync(gestor, representante, aguardandoGestor, aguardandoProtecao, cancelado);
    }

    private async Task<Guid> CriarPedidoCanceladoAsync()
    {
        await _apoio.SemearPedidosParaSiMesmaAsync("total.cancelado", 1);
        using HttpClient solicitante = _apoio.Cliente("total.cancelado");
        using ConsultaPaginada meus = new(solicitante, ApoioDosCursoresDeAutorizacao.RotaDosPedidos);
        Guid cancelado = (await meus.PercorrerAsync("fila=meus", 2)).Should().ContainSingle().Subject;
        using HttpResponseMessage resposta = await solicitante.DeleteAsync(new Uri($"{ApoioDosCursoresDeAutorizacao.RotaDosPedidos}/{cancelado}", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        return cancelado;
    }

    private static async Task ConferirTotaisPaginadosAsync(HttpClient gestor, HttpClient representante,
        IReadOnlyList<Guid> aguardandoGestor, IReadOnlyList<Guid> aguardandoProtecao, Guid cancelado)
    {
        using JsonDocument totaisDoGestor = await TotaisAsync(gestor);
        using JsonDocument totaisDoRepresentante = await TotaisAsync(representante);
        using ConsultaPaginada filaDoGestor = new(gestor, ApoioDosCursoresDeAutorizacao.RotaDosPedidos);
        using ConsultaPaginada filaDoRepresentante = new(representante, ApoioDosCursoresDeAutorizacao.RotaDosPedidos);
        IReadOnlyList<Guid> pedidosDoGestor = await filaDoGestor.PercorrerAsync("fila=gestor", 10);
        IReadOnlyList<Guid> pedidosDoRepresentante = await filaDoRepresentante.PercorrerAsync("fila=protecao_de_dados", 10);
        ConferirFilas(totaisDoGestor, totaisDoRepresentante, pedidosDoGestor, pedidosDoRepresentante,
            aguardandoGestor, aguardandoProtecao, cancelado);
    }

    private static void ConferirFilas(JsonDocument gestor, JsonDocument representante,
        IReadOnlyList<Guid> pedidosDoGestor, IReadOnlyList<Guid> pedidosDoRepresentante,
        IReadOnlyList<Guid> aguardandoGestor, IReadOnlyList<Guid> aguardandoProtecao, Guid cancelado)
    {
        pedidosDoGestor.Should().NotContain(cancelado).And.HaveCountGreaterThanOrEqualTo(25);
        pedidosDoRepresentante.Should().NotContain(cancelado).And.HaveCountGreaterThanOrEqualTo(23);
        ConferirSeparacao(aguardandoGestor, pedidosDoGestor, pedidosDoRepresentante);
        ConferirSeparacao(aguardandoProtecao, pedidosDoRepresentante, pedidosDoGestor);
        gestor.RootElement.GetProperty("gestaoDeAcessos").GetInt64().Should().Be(pedidosDoGestor.Count);
        gestor.RootElement.GetProperty("representanteDoControlador").ValueKind.Should().Be(JsonValueKind.Null);
        representante.RootElement.GetProperty("representanteDoControlador").GetInt64().Should().Be(pedidosDoRepresentante.Count);
        representante.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static void ConferirSeparacao(IReadOnlyList<Guid> semeados, IReadOnlyList<Guid> filaEsperada, IReadOnlyList<Guid> outraFila)
    {
        foreach (Guid pedido in semeados)
        {
            filaEsperada.Should().Contain(pedido);
            outraFila.Should().NotContain(pedido);
        }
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
        await ConferirSemLeituraComItensAsync(gestor, antes);

        using HttpResponseMessage revogacao = await RevogarAsync(gestor, concessao);
        revogacao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        int leiturasAntes = LeiturasDeOcorrencias;

        using JsonDocument totais = await TotaisAsync(gestor);

        totais.RootElement.GetProperty("providencias").GetInt64().Should().Be(antes);
        LeiturasDeOcorrencias.Should().Be(leiturasAntes);
    }

    private async Task ConferirSemLeituraComItensAsync(HttpClient gestor, long antes)
    {
        await _apoio.SemearPedidosParaSiMesmaAsync("total.sem-leitura", 1);
        int leiturasAntes = LeiturasDeOcorrencias;
        using JsonDocument totais = await TotaisAsync(gestor);
        totais.RootElement.GetProperty("providencias").GetInt64().Should().Be(antes + 1);
        totais.RootElement.GetProperty("gestaoDeAcessos").GetInt64().Should().BeGreaterThanOrEqualTo(1);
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

    private async Task<(IReadOnlyList<Guid> AguardandoGestor, IReadOnlyList<Guid> AguardandoProtecao)> SemearFilasComVariasPaginasAsync()
    {
        await _apoio.SemearPedidosParaSiMesmaAsync("total.gestor", 25);
        await _apoio.SemearPedidosParaSiMesmaAsync("total.representante", 23);
        await _apoio.AguardarAProtecaoDeDadosAsync("total.representante");

        IReadOnlyList<Guid> aguardandoGestor = await PedidosDaContaAsync("total.gestor");
        IReadOnlyList<Guid> aguardandoProtecao = await PedidosDaContaAsync("total.representante");
        aguardandoGestor.Should().HaveCount(25);
        aguardandoProtecao.Should().HaveCount(23);
        return (aguardandoGestor, aguardandoProtecao);
    }

    private async Task<IReadOnlyList<Guid>> PedidosDaContaAsync(string conta)
    {
        using HttpClient solicitante = _apoio.Cliente(conta);
        using ConsultaPaginada meus = new(solicitante, ApoioDosCursoresDeAutorizacao.RotaDosPedidos);
        return await meus.PercorrerAsync("fila=meus", 10);
    }

    private int LeiturasDeOcorrencias => Fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>()
        .Registrados.Count(static registro => registro.ResourceTipo is "providencia-sobre-concessao" or "pedido-de-concessao");
}

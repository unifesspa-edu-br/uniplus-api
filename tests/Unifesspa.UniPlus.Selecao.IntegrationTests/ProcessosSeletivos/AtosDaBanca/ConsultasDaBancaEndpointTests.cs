namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtosDaBanca;

using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

/// <summary>O que cada consulta da banca confere e registra, pela API, a cada vez que é pedida.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultasDaBancaEndpointTests(CascadingFixture fixture)
{
    // Sem o escape dos acentos, um nome apareceria no registro como é escrito.
    private static readonly JsonSerializerOptions ComAcentos = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static TheoryData<ConsultaDaBanca> Consultas => [.. Enum.GetValues<ConsultaDaBanca>()];

    public static TheoryData<ConsultaDaBanca, PerdaDoAcesso> ConsultasEPerdas => PerdaDoAcessoDeTeste.ComCadaPerda<ConsultaDaBanca>();

    [Theory]
    [MemberData(nameof(ConsultasEPerdas))]
    public async Task Repetir_AConsulta_ConfereDeNovoERegistraCadaPedido(ConsultaDaBanca qual, PerdaDoAcesso perda)
    {
        await using ConsultaDaBancaDeTeste consulta = await ConsultaDaBancaDeTeste.PrepararAsync(fixture, qual);
        using HttpClient cliente = fixture.Factory.CreateClient();

        await ConferirEntregaAsync(consulta, cliente, entregas: 1);
        await ConferirEntregaAsync(consulta, cliente, entregas: 2);
        await perda.AplicarAsync(fixture, consulta.Quem);
        await ConferirRecusaAsync(consulta, cliente, perda.Recusa());

        string registrado = JsonSerializer.Serialize(Registros(consulta), ComAcentos);
        consulta.Reservados.Should().AllSatisfy(reservado => registrado.Should().NotContain(reservado));
    }

    [Theory]
    [MemberData(nameof(Consultas))]
    public async Task Pedir_SemConseguirRegistrarOAcesso_503SemODado(ConsultaDaBanca qual)
    {
        await using ConsultaDaBancaDeTeste consulta = await ConsultaDaBancaDeTeste.PrepararAsync(fixture, qual);
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(
            static builder => builder.ConfigureTestServices(static services => services.RecusarRegistroDeInscricao()));
        using HttpClient cliente = host.CreateClient();

        using HttpResponseMessage resposta = await consulta.PedirAsync(cliente);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await ConferirSemODadoAsync(consulta, resposta);
    }

    private async Task ConferirEntregaAsync(ConsultaDaBancaDeTeste consulta, HttpClient cliente, int entregas)
    {
        using HttpResponseMessage resposta = await consulta.PedirAsync(cliente);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(consulta.Entregue);
        Registros(consulta).Where(registro => registro.Permitido && consulta.DaEntrega(registro)).Should().HaveCount(entregas);
    }

    private async Task ConferirRecusaAsync(ConsultaDaBancaDeTeste consulta, HttpClient cliente, HttpStatusCode recusa)
    {
        int anteriores = Registros(consulta).Length;

        using HttpResponseMessage resposta = await consulta.PedirAsync(cliente);

        resposta.StatusCode.Should().Be(recusa, await resposta.Content.ReadAsStringAsync());
        await ConferirSemODadoAsync(consulta, resposta);
        RegistroDecisaoAcesso[] novos = Registros(consulta)[anteriores..];
        novos.Should().OnlyContain(registro => !registro.Permitido);
        novos.Select(static registro => registro.Permissao).Should().BeEquivalentTo(consulta.Recusadas);
    }

    private static async Task ConferirSemODadoAsync(ConsultaDaBancaDeTeste consulta, HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().NotContain(consulta.Entregue);
        consulta.Reservados.Should().AllSatisfy(reservado => corpo.Should().NotContain(reservado));
    }

    private RegistroDecisaoAcesso[] Registros(ConsultaDaBancaDeTeste consulta) =>
        [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(consulta.Quem.Pessoa.Conta)];
}

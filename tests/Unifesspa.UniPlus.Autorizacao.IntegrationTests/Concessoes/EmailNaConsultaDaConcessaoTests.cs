namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Concessoes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class EmailNaConsultaDaConcessaoTests(AutorizacaoEndpointFixture fixture) : ConcessaoEndpointTestBase(fixture)
{
    private const string Nome = "Beneficiária Exemplo";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_PorPermissao_ExibeEmailSomenteParaAdministrar(bool administra)
    {
        Identidade beneficiaria = new(Leandro.Emissor, "beneficiaria.exemplo", Nome);
        Guid perfil = await CriarPerfilComumAsync();
        Guid id = await ConcederAsync(perfil, beneficiaria, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        using HttpClient cliente = await ClienteDeGovernancaAsync(
            Pessoa($"leitura.{Guid.NewGuid()}"), administra ? TipoDeGovernanca.GestorDeAcessos : TipoDeGovernanca.GestorDeProtecaoDeDados);
        using JsonDocument detalhe = await LerAsync(cliente, $"{Rota}/{id}");
        using JsonDocument pagina = await LerAsync(cliente, $"{Rota}?perfil={perfil}");
        Conferir(detalhe.RootElement, administra);
        Conferir(pagina.RootElement.EnumerateArray().Single(), administra);
    }

    [Fact]
    public async Task Consultar_PorAdministrador_RegistraCadaLeituraSemEmail()
    {
        Guid perfil = await CriarPerfilComumAsync();
        Guid id = await ConcederAsync(perfil, Leandro, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        using HttpClient cliente = await ClienteDoGestorAsync(Pessoa($"registro.{Guid.NewGuid()}"));
        RegistroDeDecisoesDeTeste registro = Fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>();
        int antes = registro.Registrados.Count;

        using JsonDocument detalhe = await LerAsync(cliente, $"{Rota}/{id}");
        using JsonDocument lista = await LerAsync(cliente, $"{Rota}?perfil={perfil}");

        RegistroDecisaoAcesso[] gravados = registro.Registrados.Skip(antes).ToArray();
        gravados.Count(r => r.ResourceTipo == "concessao" && r.ResourceId == id && r.Permissao == Administrar).Should().Be(2);
        gravados.Should().OnlyContain(r => !r.ToString().Contains(EmailDoBeneficiario, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Consultar_SemPermissao_RecusaListaEDetalhe()
    {
        Guid id = await ConcederAsync(await CriarPerfilComumAsync(), Leandro, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        using HttpClient cliente = Cliente(Pessoa($"sem.permissao.{Guid.NewGuid()}"));
        using HttpResponseMessage lista = await cliente.GetAsync(new Uri(Rota, UriKind.Relative));
        using HttpResponseMessage detalhe = await cliente.GetAsync(new Uri($"{Rota}/{id}", UriKind.Relative));
        lista.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        detalhe.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await lista.Content.ReadAsStringAsync()).Should().NotContain(EmailDoBeneficiario);
        (await detalhe.Content.ReadAsStringAsync()).Should().NotContain(EmailDoBeneficiario);
    }

    [Fact]
    public async Task Revogar_ComEmailLidoNoDetalhe_Revoga()
    {
        Guid id = await ConcederAsync(await CriarPerfilComumAsync(), Leandro, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        using HttpClient cliente = await ClienteDoGestorAsync(Diogo);
        using JsonDocument detalhe = await LerAsync(cliente, $"{Rota}/{id}");
        string? email = detalhe.RootElement.GetProperty("emailDoBeneficiario").GetString();
        using HttpResponseMessage resposta = await RevogarAsync(cliente, id, email);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Revogar_EmailDivergente_NaoExpoeEmailsNaRecusa()
    {
        const string divergente = "outra@exemplo.edu.br";
        Guid id = await ConcederAsync(await CriarPerfilComumAsync(), Leandro, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        using HttpClient cliente = await ClienteDoGestorAsync(Diogo);
        using HttpResponseMessage resposta = await RevogarAsync(cliente, id, divergente);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        corpo.Should().Contain("uniplus.autorizacao.concessao.confirmacao_divergente").And.NotContain(divergente).And.NotContain(EmailDoBeneficiario);
    }

    private static void Conferir(JsonElement item, bool administra)
    {
        item.GetProperty("beneficiario").GetProperty("nome").GetString().Should().Be(Nome);
        bool temEmail = item.TryGetProperty("emailDoBeneficiario", out JsonElement email);
        temEmail.Should().Be(administra);
        if (administra)
        {
            email.GetString().Should().Be(EmailDoBeneficiario);
        }
    }
}

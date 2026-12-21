namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class NomesIdentificadoresNaConsultaEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => new ConcessoesDasPersonas(fixture).RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Lista_ComConsultaDeIdentificadores_ExibeNomeSocialECpfMascarado()
    {
        CenarioDeAcessoAosDados c = await new CenarioDeNomesIdentificadores(fixture).SemearAsync(nameof(Lista_ComConsultaDeIdentificadores_ExibeNomeSocialECpfMascarado));
        await new CenarioDeNomesIdentificadores(fixture).ConcederAsync(c, PermissaoSelecao.DadosIdentificadoresConsultar);
        using HttpResponseMessage resposta = await new RequisicoesAutenticadas(fixture).GetAsync(PersonasDoAcesso.Leandro, c.RotaDaLista());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement linha = json.RootElement.EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == c.InscricaoId);
        linha.GetProperty("nome").GetProperty("valor").GetString().Should().Be(PersonasDeTeste.NomeSocialFernandaDrumond);
        linha.GetProperty("cpf").GetProperty("valor").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        corpo.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        new DecisoesDeAcessoRegistradas(fixture).DosDados(c.Processo.Id, PermissaoSelecao.DadosIdentificadoresConsultar)
            .Select(r => r.ResourceId).Should().BeEquivalentTo([c.InscricaoId, c.InscricaoDeErick, c.InscricaoDaServidora, c.InscricaoComGrupo]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lista_SemConsultaDeIdentificadores_OmiteNome(bool revelar)
    {
        CenarioDeAcessoAosDados c = await new CenarioDeNomesIdentificadores(fixture).SemearAsync(nameof(Lista_SemConsultaDeIdentificadores_OmiteNome));
        await new CenarioDeNomesIdentificadores(fixture).ConcederAsync(c, revelar ? PermissaoSelecao.DadosIdentificadoresRevelar : PermissaoSelecao.DadosPessoaisConsultar);
        using HttpResponseMessage resposta = await new RequisicoesAutenticadas(fixture).GetAsync(PersonasDoAcesso.Leandro, c.RotaDaLista());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement linha = json.RootElement.EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == c.InscricaoId);
        linha.TryGetProperty("nome", out _).Should().BeFalse();
        corpo.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond);
    }

}

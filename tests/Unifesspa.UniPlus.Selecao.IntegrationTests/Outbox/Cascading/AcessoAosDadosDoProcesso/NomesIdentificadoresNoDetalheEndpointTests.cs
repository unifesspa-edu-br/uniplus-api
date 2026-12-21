namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class NomesIdentificadoresNoDetalheEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => new ConcessoesDasPersonas(fixture).RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Detalhe_ComConsulta_ExibeNomesECpfMascarado()
    {
        CenarioDeAcessoAosDados c = await PrepararAsync(PermissaoSelecao.DadosIdentificadoresConsultar);
        using HttpResponseMessage resposta = await new RequisicoesAutenticadas(fixture).GetAsync(PersonasDoAcesso.Leandro, c.RotaDoDetalhe(c.InscricaoId));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement[] itens = Itens(json.RootElement);
        ConferirItem(itens, "NOME", PersonasDeTeste.NomeFernandaDrumond);
        ConferirItem(itens, "NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond);
        ConferirItem(itens, "CPF", PersonasDeTeste.FernandaDrumond.Mascarado);
        corpo.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        new DecisoesDeAcessoRegistradas(fixture).DosDados(c.Processo.Id, PermissaoSelecao.DadosIdentificadoresConsultar)
            .Count(r => r.InscricaoId == c.InscricaoId).Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Detalhe_SemConsulta_OmiteNomes(bool revelar)
    {
        CenarioDeAcessoAosDados c = await PrepararAsync(revelar ? PermissaoSelecao.DadosIdentificadoresRevelar : PermissaoSelecao.DadosPessoaisConsultar);
        using HttpResponseMessage resposta = await new RequisicoesAutenticadas(fixture).GetAsync(PersonasDoAcesso.Leandro, c.RotaDoDetalhe(c.InscricaoId));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        Itens(json.RootElement).Should().NotContain(i => i.GetProperty("dadoCodigo").GetString() == "NOME" || i.GetProperty("dadoCodigo").GetString() == "NOME_SOCIAL");
        corpo.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond);
    }

    private async Task<CenarioDeAcessoAosDados> PrepararAsync(PermissaoSelecao permissao)
    {
        CenarioDeAcessoAosDados c = await new CenarioDeNomesIdentificadores(fixture).SemearAsync(nameof(NomesIdentificadoresNoDetalheEndpointTests));
        await new CenarioDeNomesIdentificadores(fixture).ConcederAsync(c, permissao);
        return c;
    }

    private static JsonElement[] Itens(JsonElement detalhe) =>
        [.. detalhe.GetProperty("secoes").EnumerateArray().SelectMany(s => s.GetProperty("itens").EnumerateArray())];

    private static void ConferirItem(JsonElement[] itens, string codigo, string valor)
    {
        JsonElement item = itens.Single(i => i.GetProperty("dadoCodigo").GetString() == codigo);
        item.GetProperty("valor").GetString().Should().Be(valor);
        item.GetProperty("podeRevelar").GetBoolean().Should().BeFalse();
    }
}

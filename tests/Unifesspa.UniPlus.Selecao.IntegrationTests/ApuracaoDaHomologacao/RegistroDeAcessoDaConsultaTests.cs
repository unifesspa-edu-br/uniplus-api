namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistroDeAcessoDaConsultaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_PaginaDeTres_RegistraSomenteInscricoesRetornadas()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(7);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(Rota(cenario) + "?limit=3", pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        Guid[] ids = Ids(corpo);
        ids.Should().HaveCount(3);
        Registros(cenario, pessoa).Select(r => r.InscricaoId!.Value).Should().BeEquivalentTo(ids);
        ConferirRegistro(cenario, pessoa, corpo);
    }

    [Fact]
    public async Task Consultar_CursorInvalido_NaoRegistraAcessoAInscricao()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(4);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(Rota(cenario) + "?cursor=invalido", pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.IsSuccessStatusCode.Should().BeFalse();
        Registros(cenario, pessoa).Should().BeEmpty();
    }

    private void ConferirRegistro(CenarioDaConsultaComPostgres cenario, string pessoa, string corpo)
    {
        string permissao = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo;
        Registros(cenario, pessoa).Should().OnlyContain(r => r.Permissao == permissao);
        using JsonDocument pagina = JsonDocument.Parse(corpo);
        string numero = pagina.RootElement[0].GetProperty("numeroInscricao").GetString()!;
        JsonSerializer.Serialize(Registros(cenario, pessoa)).Should().NotContain(numero);
    }

    private IReadOnlyList<RegistroDecisaoAcesso> Registros(CenarioDaConsultaComPostgres cenario, string pessoa) =>
        [.. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == pessoa && r.ProcessoId == cenario.Processo.ProcessoId && r.InscricaoId is not null)];

    private static Guid[] Ids(string corpo)
    {
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return [.. documento.RootElement.EnumerateArray().Select(item => item.GetProperty("inscricaoId").GetGuid())];
    }

    private static string Rota(CenarioDaConsultaComPostgres cenario) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Ato.Fase.FaseId}/bancas/{cenario.Ato.Vinculos.BancaId}/apuracao-da-homologacao";
}

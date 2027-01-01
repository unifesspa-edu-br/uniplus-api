namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecursosSemBancaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "No modo manual, mostra o recurso e as duas bancas disponíveis")]
    public async Task Listar_ModoManual_MostraDadosEAIndicacao()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.ListarAsync();
        JsonElement item = (await ListaAsync(resposta)).EnumerateArray().Single();
        item.GetProperty("julgamentoId").GetGuid().Should().Be(cenario.JulgamentoId);
        item.GetProperty("numeroInscricao").GetString().Should().NotBeNullOrWhiteSpace();
        item.GetProperty("nome").GetString().Should().Be(PersonasDeTeste.NomeSocialFernandaDrumond);
        item.GetProperty("modalidade").ValueKind.Should().Be(JsonValueKind.Object);
        item.GetProperty("chamada").GetProperty("id").GetGuid().Should().Be(cenario.Julgamento.ChamadaId!.Value);
        item.GetProperty("recebidoEm").GetDateTimeOffset().Should().BeBefore(cenario.Julgamento.AbertoEm);
        ConferirContrato(item, cenario.FaseId);
        item.GetProperty("acoes").EnumerateArray().Select(static acao => acao.GetString()).Should().Equal("INDICAR_BANCA");
        BancasDisponiveis(item).Should().BeEquivalentTo([cenario.BancaId, cenario.OutraBancaId]);
    }

    [Fact(DisplayName = "No modo automático, mostra encaminhamento e uma banca disponível")]
    public async Task Listar_ModoAutomatico_MostraEncaminhamento()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        using HttpResponseMessage resposta = await cenario.ListarAsync();
        JsonElement item = (await ListaAsync(resposta)).EnumerateArray().Single();
        item.GetProperty("acoes").EnumerateArray().Select(static acao => acao.GetString()).Should().Equal("ENCAMINHAR");
        BancasDisponiveis(item).Should().ContainSingle();
    }

    [Fact(DisplayName = "Depois da indicação, o recurso deixa a lista e o total é zero")]
    public async Task Listar_BancaIndicada_NaoMostraRecurso()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage antes = await cenario.ListarAsync();
        (await ListaAsync(antes)).GetArrayLength().Should().Be(1);
        using HttpResponseMessage indicacao = await cenario.IndicarAsync(cenario.BancaId);
        indicacao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage depois = await cenario.ListarAsync();
        (await ListaAsync(depois)).GetArrayLength().Should().Be(0);
        depois.Headers.GetValues("X-Total-Count").Should().Equal("0");
    }

    [Fact(DisplayName = "O recurso com documento reenviado sai da lista e só volta com o reexame concluído")]
    public async Task Listar_RecursoEmReexame_SaiDaListaAteAConclusao()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarSemBancaDeRecursoAsync(fixture);
        await cenario.RecorrerAntesDoReexameAsync();
        using HttpResponseMessage emReexame = await cenario.ListarRecursosSemBancaAsync();
        (await ListaAsync(emReexame)).GetArrayLength().Should().Be(0);
        emReexame.Headers.GetValues("X-Total-Count").Should().Equal("0");
        await cenario.ConcluirOReexameAsync();
        using HttpResponseMessage depois = await cenario.ListarRecursosSemBancaAsync();
        JsonElement item = (await ListaAsync(depois)).EnumerateArray().Single();
        item.GetProperty("julgamentoId").GetGuid().Should().Be(await cenario.JulgamentoIdAsync());
        depois.Headers.GetValues("X-Total-Count").Should().Equal("1");
    }

    [Fact(DisplayName = "O recurso fora de chamada não mostra chamada nem modalidade")]
    public async Task Listar_ForaDeChamada_NaoMostraChamadaOuModalidade()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        JulgamentoDeRecurso fora = await cenario.GravarForaDeChamadaAsync(fixture);
        using HttpResponseMessage resposta = await cenario.ListarAsync();
        JsonElement item = (await ListaAsync(resposta)).EnumerateArray().Single(item => item.GetProperty("julgamentoId").GetGuid() == fora.Id);
        item.TryGetProperty("chamada", out _).Should().BeFalse();
        item.TryGetProperty("modalidade", out _).Should().BeFalse();
    }

    [Fact(DisplayName = "Sem permissão, em outra unidade ou com fase inexistente, a resposta é a mesma")]
    public async Task Listar_SemAcessoOuFaseInexistente_DevolveMesmaRecusa()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        string outraUnidade = await cenario.ContaDeOutraUnidadeAsync();
        using HttpResponseMessage semPermissao = await cenario.ListarAsync(por: Guid.NewGuid().ToString());
        using HttpResponseMessage outra = await cenario.ListarAsync(por: outraUnidade);
        using HttpResponseMessage inexistente = await cenario.ListarAsync(faseId: Guid.NewGuid());
        JsonNode corpo = await RecusaAsync(semPermissao);
        JsonNode.DeepEquals(corpo, await RecusaAsync(outra)).Should().BeTrue();
        JsonNode.DeepEquals(corpo, await RecusaAsync(inexistente)).Should().BeTrue();
    }

    [Fact(DisplayName = "A resposta não mostra contas das bancas nem informações da avaliação")]
    public async Task Listar_ComBancas_NaoMostraDadosProtegidos()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        string[] protegidos = await cenario.DadosProtegidosAsync();
        using HttpResponseMessage resposta = await cenario.ListarAsync();
        await ListaAsync(resposta);
        string corpo = (await resposta.Content.ReadAsStringAsync()).Replace("bancaDoParecer", "", StringComparison.OrdinalIgnoreCase);
        // O número da inscrição, penúltimo da lista, é o único que a relação mostra.
        foreach (string dado in protegidos.Where((_, posicao) => posicao != protegidos.Length - 2)) corpo.Should().NotContain(dado);
        corpo.Should().NotContainEquivalentOf("parecer").And.NotContainEquivalentOf("impedid").And.NotContainEquivalentOf("avaliou");
    }

    [Fact(DisplayName = "A consulta registra o acesso à inscrição exibida")]
    public async Task Listar_ComRecurso_RegistraAcessoAInscricao()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        using HttpResponseMessage resposta = await cenario.ListarAsync();
        (await ListaAsync(resposta)).GetArrayLength().Should().Be(1);
        IReadOnlyList<RegistroDecisaoAcesso> registros = fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados;
        registros.Should().Contain(registro => registro.ProcessoId == cenario.ProcessoId && registro.InscricaoId == cenario.Julgamento.InscricaoId
            && registro.AtorContaId == cenario.Conta && registro.Permitido);
    }

    private static Guid[] BancasDisponiveis(JsonElement item) => [.. item.GetProperty("bancas").EnumerateArray()
        .Where(static banca => banca.GetProperty("podeReceber").GetBoolean()).Select(static banca => banca.GetProperty("bancaId").GetGuid())];

    private static void ConferirContrato(JsonElement item, Guid faseId)
    {
        item.TryGetProperty("apresentadoEm", out _).Should().BeFalse();
        item.TryGetProperty("faseNome", out _).Should().BeFalse();
        item.TryGetProperty("etapaNome", out _).Should().BeFalse();
        item.TryGetProperty("tipoDeDecisao", out _).Should().BeFalse();
        JsonElement contestado = item.GetProperty("contestado");
        contestado.GetProperty("fase").GetProperty("id").GetGuid().Should().Be(faseId);
        contestado.GetProperty("fase").GetProperty("nome").GetString().Should().NotBeNullOrEmpty();
        contestado.TryGetProperty("etapa", out _).Should().BeFalse();
        contestado.GetProperty("tipoDeDecisao").GetProperty("codigo").GetString().Should().NotBeNullOrEmpty();
        contestado.GetProperty("tipoDeDecisao").GetProperty("rotulo").GetString().Should().NotBeNullOrEmpty();
        JsonElement banca = item.GetProperty("bancas").EnumerateArray().First();
        banca.TryGetProperty("tipo", out _).Should().BeFalse();
        banca.GetProperty("nome").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task<JsonElement> ListaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }

    private static async Task<JsonNode> RecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        JsonNode resultado = JsonNode.Parse(corpo)!;
        resultado.AsObject().Remove("traceId");
        resultado.AsObject().Remove("instance");
        return resultado;
    }
}

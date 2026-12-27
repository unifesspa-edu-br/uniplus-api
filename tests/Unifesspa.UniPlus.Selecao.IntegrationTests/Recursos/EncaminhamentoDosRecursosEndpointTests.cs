namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncaminhamentoDosRecursosEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Indicar_NoModoManual_GravaQuemIndicou()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.IndicarAsync(cenario.BancaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        EncaminhamentoDoRecurso gravado = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Subject;
        (gravado.BancaId, gravado.IndicadoPorEmissor, gravado.IndicadoPorContaId)
            .Should().Be((cenario.BancaId, TestAuthHandler.DefaultIssuer, cenario.Conta));
    }

    [Fact]
    public async Task Indicar_JulgamentoInexistenteDeOutroProcessoOuSemPermissao_DevolveAMesmaRecusa()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await using RecursoSemBancaPeloEndpoint outro = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        using HttpResponseMessage inexistente = await cenario.IndicarAsync(cenario.BancaId, julgamentoId: Guid.NewGuid());
        using HttpResponseMessage deOutro = await cenario.IndicarAsync(cenario.BancaId, julgamentoId: outro.JulgamentoId);
        using HttpResponseMessage semPermissao = await cenario.IndicarAsync(cenario.BancaId, por: $"conta-{Guid.NewGuid():N}");
        JsonNode corpo = await RecusaNaoEncontradaAsync(inexistente);
        JsonNode.DeepEquals(corpo, await RecusaNaoEncontradaAsync(deOutro)).Should().BeTrue();
        JsonNode.DeepEquals(corpo, await RecusaNaoEncontradaAsync(semPermissao)).Should().BeTrue();
    }

    [Fact]
    public async Task Indicar_JaEncaminhado_RecusaSemMudarABanca()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage primeira = await cenario.IndicarAsync(cenario.BancaId);
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeira.Content.ReadAsStringAsync());
        await ExigirRecusaAsync(await cenario.IndicarAsync(cenario.OutraBancaId), HttpStatusCode.Conflict, "ja_encaminhado");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(cenario.BancaId);
    }

    [Fact]
    public async Task Encaminhar_NoModoManual_Recusa()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await ExigirRecusaAsync(await cenario.EncaminharAsync(), HttpStatusCode.Conflict, "analise_manual");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_BancaDeOutraAnalise_RecusaNoCampoBanca()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.IndicarAsync(cenario.BancaDeOutraAnaliseId);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.recurso.banca_nao_apta").And.Contain("\"field\":\"bancaId\"");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_BancaEncerrada_Recusa()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await cenario.EncerrarBancaAsync();
        await ExigirRecusaAsync(await cenario.IndicarAsync(cenario.BancaId), HttpStatusCode.Conflict, "banca_encerrada");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_MesmaChave_DevolveAMesmaRespostaEGravaUmaVez()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await cenario.IndicarAsync(cenario.BancaId, chave);
        using HttpResponseMessage repetida = await cenario.IndicarAsync(cenario.BancaId, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(primeira.StatusCode);
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(cenario.BancaId);
    }

    private static async Task<JsonNode> RecusaNaoEncontradaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        JsonNode resultado = JsonNode.Parse(corpo)!;
        resultado.AsObject().Remove("traceId");
        resultado.AsObject().Remove("instance");
        return resultado;
    }

    private static async Task ExigirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(status, corpo);
            corpo.Should().Contain($"uniplus.selecao.recurso.{codigo}");
        }
    }
}

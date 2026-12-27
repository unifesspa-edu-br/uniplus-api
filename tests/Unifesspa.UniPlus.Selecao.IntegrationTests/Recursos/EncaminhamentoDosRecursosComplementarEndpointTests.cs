namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncaminhamentoDosRecursosComplementarEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Encaminhar_NoModoAutomatico_GravaSemQuemIndicou()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        using HttpResponseMessage resposta = await cenario.EncaminharAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        EncaminhamentoDoRecurso gravado = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Subject;
        gravado.IndicadoPorEmissor.Should().BeNull();
        gravado.IndicadoPorContaId.Should().BeNull();
    }

    [Fact]
    public async Task Indicar_NoModoAutomatico_RecusaSemGravar()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        using HttpResponseMessage resposta = await cenario.IndicarAsync(cenario.BancaId);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("analise_automatica");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_SemChave_RecusaSemGravar()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        using HttpResponseMessage resposta = await cenario.SemChaveAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, await resposta.Content.ReadAsStringAsync());
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_SemBanca_RecusaNoCampoObrigatorio()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.EnviarAsync("indicacoes-de-banca", new { }, null, null, null);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("bancaId").And.Contain("obrigatorio");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Indicar_PermissaoRetiradaDepoisDoSucesso_RecusaMesmoComAMesmaChave()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await cenario.IndicarAsync(cenario.BancaId, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeira.Content.ReadAsStringAsync());
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, cenario.Conta);
        using HttpResponseMessage repetida = await cenario.IndicarAsync(cenario.BancaId, chave);
        repetida.StatusCode.Should().Be(HttpStatusCode.NotFound, await repetida.Content.ReadAsStringAsync());
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle();
    }

    [Fact]
    public async Task Recusas_DadosDaBancaEInscricao_NaoAparecem()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        string[] protegidos = await cenario.DadosProtegidosAsync();
        protegidos.Should().HaveCount(8);
        await ConferirRecusasIniciaisAsync(cenario, protegidos);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await ConferirRecusasManuaisAsync(cenario, protegidos);
    }

    private static async Task ConferirRecusasIniciaisAsync(RecursoSemBancaPeloEndpoint cenario, string[] protegidos)
    {
        await SemDadosAsync(await cenario.SemChaveAsync(), protegidos);
        await SemDadosAsync(await cenario.IndicarAsync(cenario.BancaId, por: $"conta-{Guid.NewGuid():N}"), protegidos);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await SemDadosAsync(await cenario.IndicarAsync(cenario.BancaId), protegidos);
    }

    private static async Task ConferirRecusasManuaisAsync(RecursoSemBancaPeloEndpoint cenario, string[] protegidos)
    {
        await SemDadosAsync(await cenario.EncaminharAsync(), protegidos);
        await SemDadosAsync(await cenario.EnviarAsync("indicacoes-de-banca", new { }, null, null, null), protegidos);
        await SemDadosAsync(await cenario.IndicarAsync(cenario.BancaDeOutraAnaliseId), protegidos);
        await cenario.EncerrarBancaAsync();
        await SemDadosAsync(await cenario.IndicarAsync(cenario.BancaId), protegidos);
        using HttpResponseMessage aceita = await cenario.IndicarAsync(cenario.OutraBancaId);
        aceita.StatusCode.Should().Be(HttpStatusCode.NoContent, await aceita.Content.ReadAsStringAsync());
        await SemDadosAsync(await cenario.IndicarAsync(cenario.OutraBancaId), protegidos);
    }

    private static async Task SemDadosAsync(HttpResponseMessage resposta, string[] protegidos)
    {
        using (resposta)
        {
            ((int)resposta.StatusCode).Should().BeGreaterThanOrEqualTo(400);
            string corpo = await resposta.Content.ReadAsStringAsync();
            foreach (string dado in protegidos) corpo.Should().NotContain(dado);
        }
    }

    [Fact]
    public async Task Indicar_DuasBancasAoMesmoTempo_GravaUma()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, cenario.ProcessoId);
        Task<HttpResponseMessage> primeira = cenario.IndicarAsync(cenario.BancaId);
        Task<HttpResponseMessage> segunda = cenario.IndicarAsync(cenario.OutraBancaId);
        await trava.AguardarOperacoesEsperandoAsync(2);
        await trava.LiberarAsync();
        using HttpResponseMessage resposta1 = await primeira;
        using HttpResponseMessage resposta2 = await segunda;
        await ConferirConcorrenciaAsync(cenario, [resposta1, resposta2]);
    }

    private static async Task ConferirConcorrenciaAsync(RecursoSemBancaPeloEndpoint cenario, HttpResponseMessage[] respostas)
    {
        respostas.Should().ContainSingle(static resposta => resposta.StatusCode == HttpStatusCode.NoContent);
        HttpResponseMessage recusada = respostas.Should().ContainSingle(static resposta => resposta.StatusCode == HttpStatusCode.Conflict).Subject;
        (await recusada.Content.ReadAsStringAsync()).Should().Contain("ja_encaminhado");
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle();
    }
}

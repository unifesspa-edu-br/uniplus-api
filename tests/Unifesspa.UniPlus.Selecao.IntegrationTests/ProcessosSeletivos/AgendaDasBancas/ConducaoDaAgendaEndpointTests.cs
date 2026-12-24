namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>A agenda nas mãos de quem conduz a banca: grava só na própria banca, e perde o acesso com a função.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ConducaoDaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Theory(DisplayName = "A presidência e a vice-presidência gravam na própria banca e recebem 404 na outra")]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Gravar_QuemConduz_SoNaPropriaBanca(FuncaoNaBanca funcao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, comSegundaBanca: true);
        await agenda.HabilitarParaConduzirAsync(funcao);

        await ConferirQueGravaAsTresAsync(agenda);
        await ConferirQueNaoAcessaAOutraAsync(agenda);
    }

    [Fact(DisplayName = "Quem substitui a presidência grava na própria banca e recebe 404 na outra")]
    public async Task Gravar_QuemSubstituiAPresidencia_SoNaPropriaBanca()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, comSegundaBanca: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaConduzir);
        await agenda.SubstituirAPresidenciaAsync();

        await ConferirQueGravaAsTresAsync(agenda);
        await ConferirQueNaoAcessaAOutraAsync(agenda);
    }

    [Fact(DisplayName = "Integrante que não conduz a banca não grava, mesmo com a permissão, e continua a consultar")]
    public async Task Gravar_IntegranteSemConducao_RespondeComoProcessoInexistente()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaConsultar);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Integrante);
        object pedido = agenda.PedidoDeSessao((await agenda.NovaConvocacaoAsync()).Id);

        using HttpResponseMessage gravacao = await agenda.GravarAsync(Sessoes, pedido);

        gravacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Capacidades_QuemConduz_PodeAgendarESoAbreOsLinksComAConsulta()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);

        (await CapacidadesAsync(agenda)).Should().Be((true, false));
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaConsultar);
        (await CapacidadesAsync(agenda)).Should().Be((true, true));
    }

    private static async Task<(bool PodeAgendar, bool PodeAbrirLinks)> CapacidadesAsync(AgendaPelaRotaDeTeste agenda)
    {
        JsonElement banca = (await agenda.BancasComSessoesAsync()).Single();
        return (banca.GetProperty("podeAgendar").GetBoolean(), banca.GetProperty("podeAbrirLinks").GetBoolean());
    }

    private static async Task ConferirQueGravaAsTresAsync(AgendaPelaRotaDeTeste agenda)
    {
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id);
        object participantes = new { participantes = new[] { new { convocacaoId = (await agenda.NovaConvocacaoAsync()).Id } } };
        object outroLocal = new { inicio = Inicio, termino = Inicio.AddHours(1), local = "Sala 4 do prédio de teste" };

        using HttpResponseMessage incluida = await agenda.GravarAsync($"{Sessoes}/{sessao}/participantes", participantes, "\"1\"");
        using HttpResponseMessage alterada = await agenda.GravarAsync($"{Sessoes}/{sessao}/alteracoes", outroLocal, "\"2\"");

        (incluida.StatusCode, alterada.StatusCode).Should().Be((HttpStatusCode.Created, HttpStatusCode.Created));
    }

    // Outra pessoa, que conduz a segunda banca, entra nela: a recusa é de quem pede, e não da banca.
    private static async Task ConferirQueNaoAcessaAOutraAsync(AgendaPelaRotaDeTeste agenda)
    {
        VinculosDaBanca outra = await agenda.Cenario.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        using HttpResponseMessage gravacao = await agenda.GravarAsync(Sessoes, agenda.PedidoDeSessao(Guid.CreateVersion7()), em: outra);
        using HttpResponseMessage leitura = await agenda.EnviarAsync(HttpMethod.Get, agenda.RotaNaBanca(outra, Sessoes));
        agenda.EntrarOutraPessoa();
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia, outra);
        using HttpResponseMessage deQuemConduz = await agenda.EnviarAsync(HttpMethod.Get, agenda.RotaNaBanca(outra, Sessoes));

        (gravacao.StatusCode, leitura.StatusCode, deQuemConduz.StatusCode).Should()
            .Be((HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.OK));
    }
}

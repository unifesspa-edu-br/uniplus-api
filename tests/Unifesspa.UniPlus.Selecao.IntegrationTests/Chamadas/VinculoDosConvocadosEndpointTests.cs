namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>A verificação dos convocados pela unidade responsável pela fase.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VinculoDosConvocadosEndpointTests(CascadingFixture fixture)
{
    private readonly SistemaAcademicoDeTeste _academico = new();
    private readonly string _conta = $"conta-que-verifica-convocados-{Guid.CreateVersion7():N}";

    [Fact(DisplayName = "A unidade verifica os pendentes e a resposta guardada não é consultada de novo")]
    public async Task Verificar_ComResposta_GuardaESoInformaQuantidades()
    {
        await using CandidataInscritaDeTeste candidata = await CriarAsync(nameof(Verificar_ComResposta_GuardaESoInformaQuantidades));
        Guid chamada = await ConvocarAsync(candidata);
        await ConcederAsync();
        _academico.PossuiVinculo = true;
        using HttpResponseMessage primeira = await PedirAsync(candidata, chamada, _conta);
        using HttpResponseMessage segunda = await PedirAsync(candidata, chamada, _conta);
        await ConferirQuantidadesAsync(primeira, 1, 0);
        await ConferirQuantidadesAsync(segunda, 0, 0);
        _academico.Consultas.Should().Be(1);
        (await GuardadasAsync(candidata)).Should().Be(1);
    }

    [Fact(DisplayName = "Sem permissão na unidade da fase responde 404 e não consulta")]
    public async Task Verificar_SemPermissao_RecusaSemConsultar()
    {
        await using CandidataInscritaDeTeste candidata = await CriarAsync(nameof(Verificar_SemPermissao_RecusaSemConsultar));
        Guid chamada = await ConvocarAsync(candidata);
        using HttpResponseMessage resposta = await PedirAsync(candidata, chamada, _conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.chamada.nao_encontrada");
        _academico.Consultas.Should().Be(0);
    }

    [Fact(DisplayName = "Após o prazo de envio responde 422")]
    public async Task Verificar_PrazoEncerrado_Recusa()
    {
        await using CandidataInscritaDeTeste candidata = await CriarAsync(nameof(Verificar_PrazoEncerrado_Recusa));
        Guid chamada = await ConvocarAsync(candidata);
        await ConcederAsync();
        candidata.IrPara(FimDoEnvio.AddDays(1));
        using HttpResponseMessage resposta = await PedirAsync(candidata, chamada, _conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        _academico.Consultas.Should().Be(0);
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico todos continuam pendentes e nada é guardado")]
    public async Task Verificar_SemResposta_ContinuaPendente()
    {
        await using CandidataInscritaDeTeste candidata = await CriarAsync(nameof(Verificar_SemResposta_ContinuaPendente));
        Guid chamada = await ConvocarAsync(candidata);
        await ConcederAsync();
        using HttpResponseMessage resposta = await PedirAsync(candidata, chamada, _conta);
        await ConferirQuantidadesAsync(resposta, 0, 1);
        _academico.Consultas.Should().Be(1);
        (await GuardadasAsync(candidata)).Should().Be(0);
    }

    [Fact(DisplayName = "Enquanto espera o sistema acadêmico, a verificação dos convocados não mantém transação aberta")]
    public async Task Verificar_DuranteAEspera_NaoSeguraTransacao()
    {
        await using CandidataInscritaDeTeste candidata = await CriarAsync(nameof(Verificar_DuranteAEspera_NaoSeguraTransacao));
        Guid chamada = await ConvocarAsync(candidata);
        await ConcederAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComTransacoesDoPedido($"/chamadas/{chamada}/convocacoes/consulta-de-vinculo");
        using HttpClient cliente = host.CreateClient();
        TransacoesDoPedido transacoes = host.Services.GetRequiredService<TransacoesDoPedido>();
        int? abertas = null;
        _academico.DuranteAEspera = async () => abertas = await transacoes.AbertasAsync();
        using HttpResponseMessage resposta = await PedirAsync(candidata, chamada, _conta, cliente);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        transacoes.Aberturas.Should().BeGreaterThan(0);
        abertas.Should().Be(0);
    }

    private Task<CandidataInscritaDeTeste> CriarAsync(string nome) => CandidataInscritaDeTeste.CriarAsync(
        fixture, MontarComDocumentoDeQuemTemVinculo(nome), vinculo: _academico);

    private Task<Guid> ConcederAsync() => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, _conta, UnidadesDeTeste.Cga.OrigemId, "ingresso:convocacoes:consultar");

    private static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        return await candidata.ConsultarAsync(db => db.Set<Convocacao>().Where(item => item.Id == convocacao)
            .Select(static item => item.ChamadaId).SingleAsync());
    }

    private static Task<HttpResponseMessage> PedirAsync(CandidataInscritaDeTeste candidata, Guid chamada, string conta, HttpClient? cliente = null)
    {
        Guid fase = candidata.Processo.CronogramaFases.Single(static item => item.Chave.Valor == FaseDaChamada).Id;
        return candidata.VerificarVinculoDosConvocadosAsync(fase, chamada, conta, cliente);
    }

    private static async Task ConferirQuantidadesAsync(HttpResponseMessage resposta, int verificadas, int pendentes)
    {
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        corpo.GetProperty("verificadas").GetInt32().Should().Be(verificadas);
        corpo.GetProperty("pendentes").GetInt32().Should().Be(pendentes);
        corpo.EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo("verificadas", "pendentes");
    }

    private static Task<int> GuardadasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<ConsultaDeVinculoRecord>().CountAsync(item => item.InscricaoId == candidata.InscricaoId));
}

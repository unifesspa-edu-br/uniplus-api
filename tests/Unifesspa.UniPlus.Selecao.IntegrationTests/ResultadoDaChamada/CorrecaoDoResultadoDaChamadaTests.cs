namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>A correção do ato que publicou o resultado de uma chamada, feita pela publicação do item.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CorrecaoDoResultadoDaChamadaTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        _host = await CriarAsync(fixture);
        _publicacao = new(fixture, _host, api.Sobre(fixture));
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "A correção não abre novo prazo nem muda os resultados, e passa a ser o ato mostrado na conferência")]
    public async Task Corrigir_ResultadoDaChamada_PreservaPrazoEResultados()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 2);
        Result<AtoPublicadoDto> original = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        original.IsSuccess.Should().BeTrue(original.Error?.Message);
        PrazoDeRecurso prazo = await PrazoAsync();
        ResultadoDaAvaliacao[] resultados = await ResultadosAsync();

        Guid correcao = await CorrigirAsync(original.Value!.AtoId);

        (await PrazoAsync()).Should().BeEquivalentTo(prazo);
        resultados.Should().HaveCount(2).And.OnlyContain(resultado => resultado.AtoId == original.Value!.AtoId);
        (await ResultadosAsync()).Should().BeEquivalentTo(resultados);
        await ConferirConferenciaAsync(convocados.Chamada.Id, correcao, prazo);
    }

    private Task<PrazoDeRecurso> PrazoAsync() => _host.NoBancoAsync(db =>
        db.PrazosDeRecurso.AsNoTracking().SingleAsync(prazo => prazo.ProcessoSeletivoId == _host.Processo.Id));

    private Task<ResultadoDaAvaliacao[]> ResultadosAsync() => _host.NoBancoAsync(async db =>
    {
        List<Guid> atos = await db.AtosDoProcesso.Where(ato => ato.ProcessoSeletivoId == _host.Processo.Id).Select(static ato => ato.Id).ToListAsync();
        return await db.ResultadosDasAvaliacoes.AsNoTracking().Where(resultado => atos.Contains(resultado.AtoId)).ToArrayAsync();
    });

    private async Task<Guid> CorrigirAsync(Guid original)
    {
        Dictionary<string, object?> campos = ApoioDasRecusasJuntasDosAtos.CamposDoItem(await _publicacao.DocumentoAsync());
        campos["atoCorrigidoId"] = original;
        campos["motivoDaCorrecao"] = "Correção de texto";
        string rota = $"/api/selecao/processos-seletivos/{_host.Processo.Id}/produtos-previstos/{_host.Preliminar.Id}/publicacoes";
        using HttpClient cliente = _publicacao.CriarCliente();
        using HttpRequestMessage pedido = EnvioPelaUnidadeDaFaseDeTeste.Pedido(HttpMethod.Post, PublicaNoCga, rota, campos);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
    }

    private async Task ConferirConferenciaAsync(Guid chamadaId, Guid correcao, PrazoDeRecurso prazo)
    {
        using HttpClient cliente = _publicacao.CriarCliente();
        using HttpResponseMessage resposta = await ObterAsync(cliente, PublicaNoCga, _host.Rota(chamadaId));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement conferencia = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        conferencia.GetProperty("ato").GetProperty("id").GetGuid().Should().Be(correcao);
        conferencia.GetProperty("recurso").GetProperty("encerraEm").GetDateTimeOffset().Should().Be(prazo.FimExclusivo);
        conferencia.GetProperty("podePublicar").GetBoolean().Should().BeFalse();
    }
}

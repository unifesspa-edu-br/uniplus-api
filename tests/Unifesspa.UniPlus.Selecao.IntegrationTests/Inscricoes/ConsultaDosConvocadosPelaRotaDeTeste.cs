namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Uma pessoa que consulta, pela API, os convocados para a avaliação biopsicossocial, com o acesso que o teste lhe dá.</summary>
internal sealed class ConsultaDosConvocadosPelaRotaDeTeste(CascadingFixture fixture, ConvocadosParaAsBancasDeTeste convocados)
{
    internal static readonly DateTimeOffset InicioDaDesignacao = new(2026, 1, 20, 12, 0, 0, TimeSpan.Zero);

    internal ConvocadosParaAsBancasDeTeste Convocados => convocados;

    internal string Conta { get; } = $"banca.ficticia.{Guid.NewGuid():N}";

    private string Processo => $"/api/selecao/processos-seletivos/{convocados.ProcessoId}";

    internal string RotaDasChamadas => $"{Processo}/convocados-da-avaliacao-biopsicossocial/chamadas";

    internal static async Task<ConsultaDosConvocadosPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, string nome, bool biopsicossocial = true, bool publicoPorResposta = false) =>
        new(fixture, await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, publicoPorResposta: publicoPorResposta, biopsicossocial: biopsicossocial));

    /// <summary>A pessoa com a permissão da consulta e, como suplente, na primeira banca.</summary>
    internal async Task HabilitarAsync()
    {
        await ConcederAsync(PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar);
        await DesignarAsync(TitularidadeNaBanca.Suplente);
    }

    internal Task ConcederAsync(PermissaoSelecao permissao) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, Conta, UnidadesDeTeste.Cga.OrigemId, permissao.Codigo);

    internal Task DesignarAsync(TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, DateTimeOffset? inicio = null,
        DateTimeOffset? fim = null, DateTimeOffset? revogadaEm = null) => convocados.DesignarAsync(DesignacaoNaBanca.Criar(
            convocados.Bancas[0], new(TestAuthHandler.DefaultIssuer, Conta), titularidade, FuncaoNaBanca.Integrante,
            inicio ?? InicioDaDesignacao, fim), revogadaEm);

    /// <summary>A mesma pessoa tem inscrição enviada no processo.</summary>
    internal Task InscreverAsync() => convocados.NoBancoAsync(db =>
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(convocados.ProcessoId, DateTimeOffset.UtcNow);
        inscricao.EmissorToken = TestAuthHandler.DefaultIssuer;
        inscricao.ContaId = Conta;
        db.Inscricoes.Add(inscricao);
        return db.SaveChangesAsync();
    });

    internal Task<Guid> ChamadaDeAsync(EnvioAConferir pessoa) => convocados.NoBancoAsync(db =>
        db.Set<Convocacao>().Where(convocacao => convocacao.Id == pessoa.ConvocacaoId).Select(static convocacao => convocacao.ChamadaId).SingleAsync());

    internal Task AdiarPublicacaoAsync(Guid chamadaId) => convocados.NoBancoAsync(db => db.Set<Chamada>()
        .Where(chamada => chamada.Id == chamadaId)
        .ExecuteUpdateAsync(static chamada => chamada.SetProperty(static c => c.DataPublicacao, DateTimeOffset.UtcNow.AddDays(1))));

    internal string RotaDoResumo(Guid chamadaId) => $"{Processo}/chamadas/{chamadaId}/convocados-da-avaliacao-biopsicossocial/resumo";

    internal string RotaDaLista(Guid chamadaId) => $"{Processo}/chamadas/{chamadaId}/convocados-da-avaliacao-biopsicossocial/consulta";

    internal Task<HttpResponseMessage> ObterAsync(string rota) => EnviarAsync(HttpMethod.Get, rota, corpo: null);

    internal Task<HttpResponseMessage> ConsultarAsync(string rota, object? corpo = null, WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        EnviarAsync(HttpMethod.Post, rota, JsonContent.Create(corpo ?? new { }), host);

    /// <summary>As três rotas, na ordem das chamadas, do resumo e da lista.</summary>
    internal async Task<HttpResponseMessage[]> NasTresRotasAsync(Guid chamadaId) =>
        [await ObterAsync(RotaDasChamadas), await ObterAsync(RotaDoResumo(chamadaId)), await ConsultarAsync(RotaDaLista(chamadaId))];

    internal async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, string rota, HttpContent? corpo, WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient cliente = (host ?? fixture.Factory).CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Content = corpo;
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<Guid[]> ConvocacoesAsync(HttpResponseMessage lista) =>
        [.. (await CorpoAsync(lista)).EnumerateArray().Select(static item => item.GetProperty("convocacaoId").GetGuid())];

    /// <summary>O corpo da resposta, depois de conferir que ela é 200 e não se guarda.</summary>
    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }
}

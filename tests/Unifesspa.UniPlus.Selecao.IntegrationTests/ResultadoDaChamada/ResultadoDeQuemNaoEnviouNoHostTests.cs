namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Quem não envia os documentos num processo que não cadastrou motivo de falta de envio: o resultado é publicado e a pessoa recorre.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoDeQuemNaoEnviouNoHostTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        _host = await ResultadoDaChamadaNoHostDeTeste.CriarAsync(fixture);
        _publicacao = new(fixture, _host, api.Sobre(fixture));
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "Sem motivo de falta de envio cadastrado, o resultado de quem não enviou é publicado e admite o recurso só com o pedido")]
    public async Task PublicarERecorrer_SemMotivoDeFaltaDeEnvio()
    {
        Guid inscricao = await _host.InscreverAsync(InscricaoPelaBordaDeTeste.Dono, PersonasDeTeste.FernandaDrumond);
        await GravarOComprovanteDoEnvioAsync(inscricao);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(numero: 1, inscricao);
        (await TemMotivoDeFaltaDeEnvioAsync()).Should().BeFalse();

        (await _publicacao.PublicarAsync(convocados.Chamada.Id)).IsSuccess.Should().BeTrue();

        (await OrigemDoResultadoAsync(convocados, inscricao)).Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio);
        JsonElement prazo = (await ListarRecursosAsync()).EnumerateArray().Single();
        prazo.GetProperty("podeApresentar").GetBoolean().Should().BeTrue(prazo.ToString());
        DecisaoContestadaDto contestada = Contestavel(prazo);
        contestada.TipoDeDecisao.Should().Be("ANALISE_DOCUMENTAL");
        await ApresentarAsync(prazo.GetProperty("prazoDeRecursoId").GetGuid(), contestada);
    }

    // O recurso aponta o comprovante que o envio da inscrição grava.
    private async Task GravarOComprovanteDoEnvioAsync(Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>()
            .AdicionarComprovanteAsync(ComprovanteDoEnvio(inscricaoId));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static ComprovanteInscricao ComprovanteDoEnvio(Guid inscricaoId) => ComprovanteInscricao.Emitir(
        inscricaoId, "000903", DateTimeOffset.UtcNow,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal), [], ModalidadesDoEnvio.DoComprovante(null, null));

    private Task<bool> TemMotivoDeFaltaDeEnvioAsync() => _host.NoBancoAsync(db => db.MotivosDeDecisaoDoProcesso
        .AnyAsync(motivo => motivo.ProcessoSeletivoId == _host.Processo.Id && motivo.Subclassificacao != null));

    private Task<OrigemDoResultadoDaAvaliacao> OrigemDoResultadoAsync(ConvocadosDaChamadaDeTeste convocados, Guid inscricaoId)
    {
        Guid convocacao = convocados.Pessoas.Single(pessoa => pessoa.InscricaoId == inscricaoId).ConvocacaoId;
        return _host.NoBancoAsync(db => db.ResultadosDasAvaliacoes
            .Where(resultado => resultado.ConvocacaoId == convocacao).Select(static resultado => resultado.Origem).SingleAsync());
    }

    private async Task<JsonElement> ListarRecursosAsync()
    {
        using HttpClient cliente = _publicacao.CriarCliente();
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(
            cliente, HttpMethod.Get, Recursos, "recursos-da-inscricao", null, null, null);
        return await CorpoAsync(resposta, HttpStatusCode.OK);
    }

    private async Task ApresentarAsync(Guid prazoId, DecisaoContestadaDto contestada)
    {
        using HttpClient cliente = _publicacao.CriarCliente();
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(
            cliente, HttpMethod.Post, $"{Recursos}/{prazoId}", "recibo-do-recurso", new RecursoRequest([contestada], null, null, []), null, null);
        await CorpoAsync(resposta, HttpStatusCode.Created);
    }

    private string Recursos => $"/api/selecao/processos-seletivos/{_host.Processo.Id}/inscricao/recursos";

    private static DecisaoContestadaDto Contestavel(JsonElement prazo) => prazo.GetProperty("decisoesContestaveis")
        .EnumerateArray().Single().GetProperty("decisao").Deserialize<DecisaoContestadaDto>(JsonSerializerOptions.Web)!;

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        return JsonElement.Parse(corpo);
    }
}

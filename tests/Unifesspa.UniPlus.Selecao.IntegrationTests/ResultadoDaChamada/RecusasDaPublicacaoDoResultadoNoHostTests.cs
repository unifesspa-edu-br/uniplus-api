namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>Quem não publica o resultado de uma chamada, o que falta no pedido e a rota do item, que não publica o resultado de uma fase em chamadas.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecusasDaPublicacaoDoResultadoNoHostTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private const string ChamadaNaoIndicada = "uniplus.selecao.ato_do_processo.chamada_nao_indicada";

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

    [Fact(DisplayName = "Sem permissão na unidade da fase, e com o processo, a chamada ou o resultado inexistente, a recusa é a mesma")]
    public async Task Enviar_NaoEncontradoOuSemPermissao_MesmaRecusa()
    {
        PublicarResultadoPreliminarDaChamadaCommand pedido = await PedidoComTudoConcluidoAsync();

        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido, PublicaSoNaDona);
        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido with { ChamadaId = Guid.CreateVersion7() });
        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido with { ProdutoId = Guid.CreateVersion7() });
        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido with { ProcessoSeletivoId = Guid.CreateVersion7() });
    }

    [Fact(DisplayName = "Quem publica na fase e está inscrito no processo recebe a recusa do impedimento")]
    public async Task Enviar_InscritoNoProcesso_RecusaDoImpedimento()
    {
        PublicarResultadoPreliminarDaChamadaCommand pedido = await PedidoComTudoConcluidoAsync();
        await _host.InscreverAsync(PublicaNoCga);

        await ConferirRecusaAsync(AcessoAoProcesso.ImpedidoPorInscricao, pedido);
    }

    [Fact(DisplayName = "Sem dizer quem assina, nada é publicado, mesmo com todas as avaliações concluídas")]
    public async Task Enviar_SemAssinante_Recusa()
    {
        PublicarResultadoPreliminarDaChamadaCommand pedido = await PedidoComTudoConcluidoAsync();

        await ConferirRecusaAsync(AusenciasNosDadosDoAto.Assinante().Error, pedido with { Assinante = null });
    }

    [Fact(DisplayName = "A rota do item recusa o resultado de uma fase organizada em chamadas, mesmo com todas as avaliações concluídas")]
    public async Task PublicarPelaRotaDoItem_FaseEmChamadas_PedeAChamada()
    {
        await PedidoComTudoConcluidoAsync();
        int antes = await ContarAtosAsync();

        using HttpResponseMessage resposta = await _publicacao.PublicarPelaRotaDoItemAsync(_host.Preliminar.Id);

        resposta.StatusCode.Should().Be(System.Net.HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be(ChamadaNaoIndicada);
        problema.TryGetProperty("errors", out _).Should().BeFalse();
        (await ContarAtosAsync()).Should().Be(antes);
    }

    private async Task<PublicarResultadoPreliminarDaChamadaCommand> PedidoComTudoConcluidoAsync()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        return _publicacao.Pedido(convocados.Chamada.Id, await _publicacao.DocumentoAsync());
    }

    private async Task ConferirRecusaAsync(DomainError esperada, PublicarResultadoPreliminarDaChamadaCommand pedido, string conta = PublicaNoCga)
    {
        int antes = await ContarAtosAsync();

        Result<AtoPublicadoDto> resposta = await _publicacao.EnviarAsync(pedido, conta);

        resposta.Errors.Select(static recusa => recusa.Error).Should().Equal(esperada);
        (await ContarAtosAsync()).Should().Be(antes);
    }

    private Task<int> ContarAtosAsync() => ApoioDasRecusasJuntasDosAtos.ContarAtosDoProcessoAsync(fixture.Factory, _host.Processo.Id);
}

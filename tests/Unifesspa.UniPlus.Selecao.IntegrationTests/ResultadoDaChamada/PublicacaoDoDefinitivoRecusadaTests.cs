namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Security.Claims;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDoDefinitivoRecusadaTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly RelogioControlado _relogio = new();
    private ResultadoDaChamadaNoHostDeTeste _dados = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;
    private WebApplicationFactory<HostAssemblyMarker> _api = null!;

    public async Task InitializeAsync()
    {
        _relogio.ParaNo(PublicacaoDoResultadoNoHostDeTeste.Agora);
        _dados = await ResultadoDaChamadaNoHostDeTeste.CriarAsync(fixture);
        _api = fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio))));
        _publicacao = new(fixture, _dados, _api);
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public async Task DisposeAsync()
    {
        await _dados.RemoverConcessoesAsync();
        await _api.DisposeAsync();
    }

    [Fact(DisplayName = "O definitivo já publicado da chamada é recusado e não cria outro ato")]
    public async Task Publicar_DefinitivoJaPublicado_RecusaSemOutroAto()
    {
        Guid chamada = await PublicarPreliminarEEncerrarPrazoAsync();
        Result<AtoPublicadoDto> primeiro = await _publicacao.PublicarDefinitivoAsync(chamada);
        primeiro.IsSuccess.Should().BeTrue(primeiro.Error?.Message);
        int antes = await ContarAtosAsync();

        Result<AtoPublicadoDto> repetido = await _publicacao.PublicarDefinitivoAsync(chamada);

        repetido.Errors.Select(static erro => erro.Error.Code).Should().Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        (await ContarAtosAsync()).Should().Be(antes);
        (await ContarJulgamentosAsync()).Should().Be(0);
    }

    [Fact(DisplayName = "Quem não tem a permissão de publicar é recusado e nada é gravado")]
    public async Task Publicar_SemPermissao_RecusaSemGravar()
    {
        Guid chamada = await PublicarPreliminarEEncerrarPrazoAsync();
        int antes = await ContarAtosAsync();
        PublicarResultadoDefinitivoDaChamadaCommand pedido = await PedidoAsync(chamada);

        Result<AtoPublicadoDto> resposta = await EnviarSemPermissaoAsync(pedido);

        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(ResultadoDaChamadaErrors.NaoEncontrado().Code);
        (await ContarAtosAsync()).Should().Be(antes);
        (await ContarJulgamentosAsync()).Should().Be(0);
    }

    private async Task<Guid> PublicarPreliminarEEncerrarPrazoAsync()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        DateTimeOffset fim = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>()
            .Where(prazo => prazo.AtoId == preliminar.Value!.AtoId).Select(prazo => prazo.FimExclusivo).SingleAsync());
        _relogio.ParaNo(fim.AddSeconds(1));
        return convocados.Chamada.Id;
    }

    private async Task<PublicarResultadoDefinitivoDaChamadaCommand> PedidoAsync(Guid chamada)
    {
        Guid produto = _dados.Fase.Produtos.Single(static item => item.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        return new(_dados.Processo.Id, chamada, produto, "6/2026", new DateOnly(2026, 2, 11),
            PublicacaoDoResultadoNoHostDeTeste.Assinante, await _publicacao.DocumentoAsync(), true);
    }

    private async Task<Result<AtoPublicadoDto>> EnviarSemPermissaoAsync(PublicarResultadoDefinitivoDaChamadaCommand pedido)
    {
        await using AsyncServiceScope escopo = _api.Services.CreateAsyncScope();
        DefaultHttpContext requisicao = new() { RequestServices = escopo.ServiceProvider };
        requisicao.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", ResultadoDaChamadaNoHostDeTeste.PublicaSoNaDona), new Claim("iss", TestAuthHandler.DefaultIssuer),
                new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        escopo.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = requisicao;
        return await escopo.ServiceProvider.GetRequiredService<ICommandBus>().Send(pedido);
    }

    private Task<int> ContarAtosAsync() => _dados.NoBancoAsync(db => db.Set<AtoDoProcesso>()
        .CountAsync(ato => ato.ProcessoSeletivoId == _dados.Processo.Id));

    private Task<int> ContarJulgamentosAsync() => _dados.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>()
        .CountAsync(julgamento => julgamento.ProcessoSeletivoId == _dados.Processo.Id));
}

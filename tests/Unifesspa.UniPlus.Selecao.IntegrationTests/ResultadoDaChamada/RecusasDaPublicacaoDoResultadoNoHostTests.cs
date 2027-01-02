namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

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

    [Fact(DisplayName = "Sem a lista, ou sem o PDF assinado dela, nada é publicado, mesmo com todas as avaliações concluídas")]
    public async Task Enviar_SemListaOuSemAssinado_Recusa()
    {
        PublicarResultadoPreliminarDaChamadaCommand pedido = await PedidoComTudoConcluidoAsync();

        await ConferirCodigosAsync(pedido with { DocumentoDoResultadoId = null }, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await ConferirCodigosAsync(pedido with { ArquivosAssinados = [] }, PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
    }

    [Fact(DisplayName = "Erro no pedido, assinado ausente e política não confirmada saem juntos, nesta ordem, e nada é gravado")]
    public async Task Enviar_VariasCausas_SaemJuntas()
    {
        PublicarResultadoPreliminarDaChamadaCommand pedido = await PedidoComTudoConcluidoAsync();

        await ConferirCodigosAsync(
            pedido with { DataDoAto = null, ArquivosAssinados = [], PoliticaDeDivulgacaoConfirmada = false },
            AusenciasNosDadosDoAto.Data().Error.Code,
            PublicacaoDoResultadoErrorCodes.SemArquivoAssinado,
            AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada);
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

    [Fact]
    public async Task Publicar_SubstituicaoEmCurso_ApenasQuemTemPermissaoNaUnidadePublica()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        PublicarResultadoPreliminarDaChamadaCommand pedido = await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);
        await RegistrarSubstituicaoAsync(convocados.Chamada.VersaoConfiguracaoId);

        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido, PublicaSoNaDona);
        await ConferirRecusaAsync(ResultadoDaChamadaErrors.NaoEncontrado(), pedido, ContaDaVice);
        Result<AtoPublicadoDto> resposta = await _publicacao.EnviarAsync(pedido, PublicaNoCga);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }

    private const string ContaDaVice = "vice-da-banca";

    private Task<bool> RegistrarSubstituicaoAsync(Guid versao) => _host.NoBancoAsync(async db =>
    {
        Guid banca = _host.Fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental).Id;
        PessoaDaBanca presidencia = new(TestAuthHandler.DefaultIssuer, PublicaSoNaDona);
        PessoaDaBanca vice = new(TestAuthHandler.DefaultIssuer, ContaDaVice);
        Guid portaria = await PrepararPortariaAsync(db, banca, presidencia, vice);
        (DesignacaoNaBanca titular, DesignacaoNaBanca substituta) = PrepararDesignacoes(banca, portaria, versao, presidencia, vice);
        db.AddRange(titular, substituta);
        DateTimeOffset agora = PublicacaoDoResultadoNoHostDeTeste.Agora;
        db.Add(SubstituicaoNaBanca.Criar(banca, titular.Id, substituta.Id,
            PeriodoDaSubstituicao.Criar(agora.AddDays(-1), agora.AddDays(1)), presidencia,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), agora.AddDays(-2)));
        await db.SaveChangesAsync();
        return true;
    });

    private async Task<Guid> PrepararPortariaAsync(UniPlusDbContext db, Guid banca, PessoaDaBanca presidencia, PessoaDaBanca vice)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(db, _host.Processo.Id, "35/2026", banca);
        await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(db, portaria.Id, presidencia, banca);
        await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(db, portaria.Id, vice, banca);
        return portaria.Id;
    }

    private static (DesignacaoNaBanca Titular, DesignacaoNaBanca Vice) PrepararDesignacoes(
        Guid banca, Guid portaria, Guid versao, PessoaDaBanca presidencia, PessoaDaBanca vice)
    {
        DateTimeOffset agora = PublicacaoDoResultadoNoHostDeTeste.Agora;
        var titular = DesignacaoNaBanca.Criar(banca, presidencia, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, agora.AddDays(-2), agora.AddDays(2));
        var substituta = DesignacaoNaBanca.Criar(banca, vice, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.VicePresidencia, agora.AddDays(-2), agora.AddDays(2));
        titular.Designar(portaria, versao, presidencia, agora.AddDays(-2));
        substituta.Designar(portaria, versao, presidencia, agora.AddDays(-2));
        return (titular, substituta);
    }

    private async Task<PublicarResultadoPreliminarDaChamadaCommand> PedidoComTudoConcluidoAsync()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        return await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);
    }

    private async Task ConferirCodigosAsync(PublicarResultadoPreliminarDaChamadaCommand pedido, params string[] codigos)
    {
        int antes = await ContarAtosAsync();

        Result<AtoPublicadoDto> resposta = await _publicacao.EnviarAsync(pedido);

        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(codigos);
        (await ContarAtosAsync()).Should().Be(antes);
        (await _host.NoBancoAsync(db => db.PrazosDeRecurso.CountAsync(p => p.ProcessoSeletivoId == _host.Processo.Id))).Should().Be(0);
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

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>O que a publicação do resultado de uma chamada grava no banco, e o que duas publicações ao mesmo tempo fazem.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GravacaoDoResultadoDaChamadaTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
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

    [Fact(DisplayName = "O ato, o prazo de recurso e o parecer que vale em cada avaliação são gravados juntos, na chamada e na versão dela")]
    public async Task Publicar_TudoConcluido_GravaTudo()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 2);

        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarAsync(convocados.Chamada.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AtoDoProcesso ato = await _host.NoBancoAsync(db => db.AtosDoProcesso.AsNoTracking().SingleAsync(a => a.Id == resposta.Value!.AtoId));
        ContextoDaPublicacao contexto = ato.PublicacaoComContexto!.Contexto!;
        (contexto.ChamadaId, contexto.VersaoDaConfiguracaoId, contexto.BancaId).Should()
            .Be((convocados.Chamada.Id, convocados.Chamada.VersaoConfiguracaoId, null));
        PrazoDeRecurso prazo = await _host.NoBancoAsync(db => db.PrazosDeRecurso.AsNoTracking().SingleAsync(p => p.AtoId == ato.Id));
        (prazo.VersaoConfiguracaoId, prazo.InicioDaAdmissao).Should()
            .Be((convocados.Chamada.VersaoConfiguracaoId, PublicacaoDoResultadoNoHostDeTeste.Agora));
        await ConferirResultadosAsync(ato.Id, quantos: 2);
    }

    [Fact(DisplayName = "Com uma avaliação sem parecer, nada é gravado")]
    public async Task Publicar_AvaliacaoSemParecer_NadaGrava()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1);

        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarSemListaAsync(convocados.Chamada.Id);

        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
        (await PublicacoesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Publicar_FaltaEParecerNaMesmaChamada_GravaAsDuasOrigens()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1);
        Guid presenca = await RegistrarFaltaAsync(convocados);
        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        List<ResultadoDaAvaliacao> resultados = await _host.NoBancoAsync(db => db.ResultadosDasAvaliacoes.AsNoTracking()
            .Where(resultado => resultado.AtoId == resposta.Value!.AtoId).ToListAsync());
        resultados.Should().HaveCount(2);
        resultados.Should().ContainSingle(resultado => resultado.Origem == OrigemDoResultadoDaAvaliacao.Falta && resultado.PresencaId == presenca);
        resultados.Should().ContainSingle(resultado => resultado.Origem == OrigemDoResultadoDaAvaliacao.Parecer && resultado.ParecerId != null);
    }

    [Fact]
    public async Task Publicar_FaltaCorrigidaParaPresenca_RecusaAvaliacaoPendente()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1);
        Guid falta = await RegistrarFaltaAsync(convocados);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid participacao = await db.Set<PresencaNaSessao>().Where(p => p.Id == falta).Select(p => p.ParticipacaoId).SingleAsync();
        await PresencaNaChamadaDeTeste.RegistrarAsync(escopo.ServiceProvider, participacao, 2, SituacaoDaPresenca.Presente);
        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarSemListaAsync(convocados.Chamada.Id);
        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
        (await PublicacoesAsync()).Should().Be(0);
    }

    private async Task<Guid> RegistrarFaltaAsync(ConvocadosDaChamadaDeTeste convocados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await PresencaNaChamadaDeTeste.RegistrarFaltaAsync(
            escopo.ServiceProvider, convocados, convocados.Pessoas[1], _publicacao.MotivoDaUltimaBanca);
    }

    [Fact(DisplayName = "Duas publicações simultâneas: uma grava o ato e um só prazo, e a outra encontra o resultado já publicado")]
    public async Task Publicar_DuasAoMesmoTempo_UmaGrava()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        ListaDaChamadaAssinada lista = await _publicacao.Listas.ProntaAsync(convocados.Chamada.Id);
        Guid primeiro = await _publicacao.DocumentoAsync();
        Guid segundo = await _publicacao.DocumentoAsync();

        Result<AtoPublicadoDto>[] respostas = await Task.WhenAll(
            _publicacao.EnviarAsync(_publicacao.Pedido(convocados.Chamada.Id, primeiro, lista)),
            _publicacao.EnviarAsync(_publicacao.Pedido(convocados.Chamada.Id, segundo, lista)));

        respostas.Should().ContainSingle(static resposta => resposta.IsSuccess);
        respostas.Single(static resposta => resposta.IsFailure).Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        (await PublicacoesAsync()).Should().Be(1);
        Guid ato = respostas.Single(static resposta => resposta.IsSuccess).Value!.AtoId;
        (await AtosComPrazoAsync()).Should().Equal(ato);
    }

    [Fact(DisplayName = "Cada chamada publica o próprio resultado do mesmo item")]
    public async Task Publicar_DuasChamadas_AmbasGravam()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        ConvocadosDaChamadaDeTeste segunda = await _publicacao.ConvocarAsync(numero: 2, pessoas: 1, comParecer: 1);

        (await _publicacao.PublicarAsync(primeira.Chamada.Id)).IsSuccess.Should().BeTrue();
        Result<AtoPublicadoDto> daSegunda = await _publicacao.PublicarAsync(segunda.Chamada.Id);

        daSegunda.IsSuccess.Should().BeTrue(daSegunda.Error?.Message);
        (await PublicacoesAsync()).Should().Be(2);
    }

    [Fact(DisplayName = "A publicação espera quem já bloqueou o processo e só confere depois dele")]
    public async Task Publicar_ProcessoBloqueado_Espera()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        // Preparado antes do bloqueio, para só o comando esperar por ele.
        PublicarResultadoPreliminarDaChamadaCommand pedido = await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);
        await using AsyncServiceScope outra = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao =
            await outra.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await outra.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(_host.Processo.Id, CancellationToken.None);

        Task<Result<AtoPublicadoDto>> publicacao = _publicacao.EnviarAsync(pedido);
        await AguardarPublicacaoEsperandoAsync(outra.ServiceProvider);
        publicacao.IsCompleted.Should().BeFalse("o processo está bloqueado por outra transação");
        await transacao.RollbackAsync();

        (await publicacao).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O parecer trocado enquanto a publicação chega faz ela esperar e recusar a lista que ficou velha")]
    public async Task Publicar_ParecerEmGravacao_EsperaERecusaAListaVelha()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        PublicarResultadoPreliminarDaChamadaCommand pedido = await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);

        Result<AtoPublicadoDto> resposta = await PublicarDuranteAGravacaoAsync(
            pedido, escopo => _publicacao.SubstituirParecerAsync(escopo, convocados.Pessoas[0]));

        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "O PDF assinado recebido enquanto a publicação chega faz ela esperar e recusar o assinado anterior")]
    public async Task Publicar_AssinadoEmRecebimento_EsperaERecusaOAnterior()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        PublicarResultadoPreliminarDaChamadaCommand pedido = await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);

        Result<AtoPublicadoDto> resposta = await PublicarDuranteAGravacaoAsync(
            pedido, escopo => ReceberOutroAssinadoAsync(escopo, pedido.ArquivosAssinados![0].AssinadoId));

        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido);
        await ConferirNadaGravadoAsync();
    }

    [Fact(DisplayName = "A lista pedida num dia continua valendo no dia seguinte, e o prazo de recurso começa na publicação")]
    public async Task Publicar_NoDiaSeguinteAoDaLista_Publica()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        PublicarResultadoPreliminarDaChamadaCommand pedido = await _publicacao.PedidoProntoAsync(convocados.Chamada.Id);
        DateTimeOffset diaSeguinte = PublicacaoDoResultadoNoHostDeTeste.Agora.AddDays(1);
        await using WebApplicationFactory<HostAssemblyMarker> depois = api.Sobre(fixture).WithWebHostBuilder(construtor =>
            construtor.ConfigureServices(servicos =>
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new RelogioFixo(diaSeguinte)))));

        Result<AtoPublicadoDto> resposta = await new PublicacaoDoResultadoNoHostDeTeste(fixture, _host, depois).EnviarAsync(pedido);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        PrazoDeRecurso prazo = await _host.NoBancoAsync(db => db.PrazosDeRecurso.AsNoTracking().SingleAsync(p => p.AtoId == resposta.Value!.AtoId));
        prazo.InicioDaAdmissao.Should().Be(diaSeguinte);
    }

    [Fact(DisplayName = "Depois da publicação, a conferência que os registros da banca consultam passa a recusar a chamada")]
    public async Task Publicar_RegistroDaBanca_PassaAEncontrarOResultado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        (await ResultadoPublicadoParaABancaAsync(convocados.Chamada.Id)).Should().BeFalse();

        (await _publicacao.PublicarAsync(convocados.Chamada.Id)).IsSuccess.Should().BeTrue();

        (await ResultadoPublicadoParaABancaAsync(convocados.Chamada.Id)).Should().BeTrue();
    }

    private async Task<bool> ResultadoPublicadoParaABancaAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Result<ConfiguracaoVigente> vigente = await escopo.ServiceProvider.GetRequiredService<ConfiguracaoVigenteDoProcesso>()
            .LerAsync(_host.Processo.Id, PublicacaoDoResultadoNoHostDeTeste.Agora, CancellationToken.None);
        Guid banca = _host.Fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental).Id;
        Result<bool> publicado = await escopo.ServiceProvider.GetRequiredService<ResultadoPublicadoDaChamada>().VerificarAsync(
            new(_host.Processo.Id, chamadaId, banca, _host.Fase.TipoFaseOrigemId, EtapaId: null), vigente.Value!, CancellationToken.None);
        return publicado.Value;
    }

    // Bloqueia o processo como o registro da banca e o recebimento do assinado fazem, grava e só confirma com a publicação esperando.
    private async Task<Result<AtoPublicadoDto>> PublicarDuranteAGravacaoAsync(
        PublicarResultadoPreliminarDaChamadaCommand pedido, Func<IServiceProvider, Task> gravar)
    {
        await using AsyncServiceScope outra = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await outra.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await outra.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarParaLeituraAsync(_host.Processo.Id, CancellationToken.None);
        await gravar(outra.ServiceProvider);
        Task<Result<AtoPublicadoDto>> publicacao = _publicacao.EnviarAsync(pedido);
        await AguardarPublicacaoEsperandoAsync(outra.ServiceProvider);
        publicacao.IsCompleted.Should().BeFalse("a gravação ainda não foi confirmada");
        await transacao.CommitAsync();
        return await publicacao;
    }

    private static async Task ReceberOutroAssinadoAsync(IServiceProvider escopo, Guid anteriorId)
    {
        UniPlusDbContext db = escopo.GetRequiredService<UniPlusDbContext>();
        Guid geradoId = await db.DocumentosAPublicar.Where(a => a.Id == anteriorId).Select(static a => a.ArquivoGeradoId!.Value).SingleAsync();
        db.Add(ListaAssinadaNoHostDeTeste.Assinado(await db.DocumentosAPublicar.SingleAsync(a => a.Id == geradoId)));
        await db.SaveChangesAsync();
    }

    private async Task ConferirNadaGravadoAsync()
    {
        (await PublicacoesAsync()).Should().Be(0);
        (await AtosComPrazoAsync()).Should().BeEmpty();
    }

    private Task<List<Guid>> AtosComPrazoAsync() => _host.NoBancoAsync(db =>
        db.PrazosDeRecurso.Where(p => p.ProcessoSeletivoId == _host.Processo.Id).Select(static p => p.AtoId).ToListAsync());

    private Task AguardarPublicacaoEsperandoAsync(IServiceProvider servicos)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        int processoDaConexao = ((NpgsqlConnection)banco.Database.GetDbConnection()).ProcessID;
        return EsperaPorCondicao.AguardarAsync(
            async token => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(
                fixture.Factory.Services, processoDaConexao, EstadoDaRetificacaoNoBanco.PadraoDaConsultaDaTravaDoProcesso,
                null, true, false, token) > 0,
            TimeSpan.FromSeconds(10), () => Task.FromResult("A publicação não esperou pela trava do processo."));
    }

    private async Task ConferirResultadosAsync(Guid atoId, int quantos)
    {
        List<ResultadoDaAvaliacao> gravados = await _host.NoBancoAsync(db =>
            db.ResultadosDasAvaliacoes.AsNoTracking().Where(resultado => resultado.AtoId == atoId).ToListAsync());
        Dictionary<Guid, Guid?> vigentes = await _host.NoBancoAsync(db =>
            db.Set<AvaliacaoDaConvocacao>().AsNoTracking().ToDictionaryAsync(static avaliacao => avaliacao.Id, static avaliacao => avaliacao.ParecerVigenteId));

        gravados.Should().HaveCount(quantos).And.OnlyContain(resultado =>
            resultado.Origem == OrigemDoResultadoDaAvaliacao.Parecer && vigentes[resultado.AvaliacaoId!.Value] == resultado.ParecerId);
    }

    private Task<int> PublicacoesAsync() => _host.NoBancoAsync(db =>
        db.AtosDoProcesso.CountAsync(ato => ato.ProcessoSeletivoId == _host.Processo.Id && ato.TipoCodigo == ProcessoComResultadoConsolidadoDeTeste.Ato));
}

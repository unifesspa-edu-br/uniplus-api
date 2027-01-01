namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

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

        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarAsync(convocados.Chamada.Id);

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
        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        resposta.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
        (await PublicacoesAsync()).Should().Be(0);
    }

    private async Task<Guid> RegistrarFaltaAsync(ConvocadosDaChamadaDeTeste convocados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await PresencaNaChamadaDeTeste.RegistrarFaltaAsync(escopo.ServiceProvider, convocados, convocados.Pessoas[1], Guid.CreateVersion7());
    }

    [Fact(DisplayName = "Duas publicações simultâneas da mesma chamada: uma grava, e a outra encontra o resultado já publicado")]
    public async Task Publicar_DuasAoMesmoTempo_UmaGrava()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);

        Result<AtoPublicadoDto>[] respostas = await Task.WhenAll(
            _publicacao.PublicarAsync(convocados.Chamada.Id), _publicacao.PublicarAsync(convocados.Chamada.Id));

        respostas.Should().ContainSingle(static resposta => resposta.IsSuccess);
        respostas.Single(static resposta => resposta.IsFailure).Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        (await PublicacoesAsync()).Should().Be(1);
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
        // Gravado antes do bloqueio, para só o comando esperar por ele.
        Guid documento = await _publicacao.DocumentoAsync();
        await using AsyncServiceScope outra = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao =
            await outra.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await outra.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(_host.Processo.Id, CancellationToken.None);

        Task<Result<AtoPublicadoDto>> publicacao = _publicacao.EnviarAsync(_publicacao.Pedido(convocados.Chamada.Id, documento));
        await AguardarPublicacaoEsperandoAsync(outra.ServiceProvider);
        publicacao.IsCompleted.Should().BeFalse("o processo está bloqueado por outra transação");
        await transacao.RollbackAsync();

        (await publicacao).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O parecer em gravação quando a publicação chega faz ela esperar e entra no resultado")]
    public async Task Publicar_ParecerEmGravacao_EsperaEIncluiOParecer()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1);
        Guid documento = await _publicacao.DocumentoAsync();
        await using AsyncServiceScope banca = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await GravarParecerSemConfirmarAsync(banca.ServiceProvider, convocados.Pessoas[1]);

        Task<Result<AtoPublicadoDto>> publicacao = _publicacao.EnviarAsync(_publicacao.Pedido(convocados.Chamada.Id, documento));
        await AguardarPublicacaoEsperandoAsync(banca.ServiceProvider);
        publicacao.IsCompleted.Should().BeFalse("o parecer ainda não foi confirmado");
        await transacao.CommitAsync();

        Result<AtoPublicadoDto> resposta = await publicacao;
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await ConferirResultadosAsync(resposta.Value!.AtoId, quantos: 2);
    }

    // Bloqueia o processo como o registro do parecer faz, grava o parecer e devolve a transação ainda por confirmar.
    private async Task<IDbContextTransaction> GravarParecerSemConfirmarAsync(IServiceProvider banca, ConvocadoDeTeste convocado)
    {
        IDbContextTransaction transacao = await banca.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await banca.GetRequiredService<IProcessoSeletivoRepository>().TravarParaLeituraAsync(_host.Processo.Id, CancellationToken.None);
        await _publicacao.IndeferirEncaminhadoAsync(banca, convocado, "9.2");
        return transacao;
    }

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

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDoDefinitivoComRecursoTests(CascadingFixture fixture) : IAsyncLifetime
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

    [Fact(DisplayName = "Publica resultado sem julgamento quando não houve envio nem recurso")]
    public async Task Publicar_PessoaNaoEnviouESemRecurso_GravaResultadoSemJulgamento()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(1, inscricao.Id);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        await ConferirFaltaDeEnvioAsync(preliminar.Value!.AtoId, convocados, inscricao.Id);
        DateTimeOffset fim = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>()
            .Where(prazo => prazo.AtoId == preliminar.Value!.AtoId).Select(prazo => prazo.FimExclusivo).SingleAsync());
        _relogio.ParaNo(fim.AddSeconds(1));
        Result<AtoPublicadoDto> definitivo = await _publicacao.PublicarDefinitivoAsync(convocados.Chamada.Id);
        definitivo.IsSuccess.Should().BeTrue(definitivo.Error?.Message);
        (await _dados.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>()
            .CountAsync(item => item.AtoId == definitivo.Value!.AtoId))).Should().Be(0);
    }

    private async Task ConferirFaltaDeEnvioAsync(Guid ato, ConvocadosDaChamadaDeTeste convocados, Guid inscricao)
    {
        Guid convocacao = convocados.Pessoas.Single(pessoa => pessoa.InscricaoId == inscricao).ConvocacaoId;
        ResultadoDaAvaliacao resultado = await _dados.NoBancoAsync(db => db.Set<ResultadoDaAvaliacao>().AsNoTracking()
            .SingleAsync(item => item.AtoId == ato && item.ConvocacaoId == convocacao));
        resultado.InscricaoId.Should().Be(inscricao);
        resultado.Origem.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio);
    }

    [Theory(DisplayName = "Grava o julgamento no resultado definitivo quando o recurso foi decidido")]
    [InlineData(SentidoDoMotivo.Favoravel)]
    [InlineData(SentidoDoMotivo.Desfavoravel)]
    public async Task Publicar_RecursoDecidido_GravaOJulgamentoDoDefinitivo(SentidoDoMotivo sentido)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(1, inscricao.Id);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        PrazoDeRecurso prazo = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>().AsNoTracking()
            .SingleAsync(item => item.AtoId == preliminar.Value!.AtoId));
        Guid julgamento = await DecidirAsync(escopo.ServiceProvider, prazo, inscricao, convocados.Chamada.Id, sentido);
        _relogio.ParaNo(prazo.FimExclusivo.AddSeconds(1));
        Result<AtoPublicadoDto> definitivo = await _publicacao.PublicarDefinitivoAsync(convocados.Chamada.Id);
        definitivo.IsSuccess.Should().BeTrue(definitivo.Error?.Message);
        await ConferirJulgamentoAsync(definitivo.Value!.AtoId, convocados.Chamada.Id, inscricao.Id, julgamento);
    }

    [Fact(DisplayName = "Recusa o definitivo sem gravar ato ou julgamento quando há recurso sem julgamento")]
    public async Task Publicar_RecursoSemJulgamento_RecusaSemGravar()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        InscricaoDoRecurso inscricao = await InscreverAsync(escopo.ServiceProvider);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(1, inscricao.Id);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        PrazoDeRecurso prazo = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>().AsNoTracking()
            .SingleAsync(item => item.AtoId == preliminar.Value!.AtoId));
        await CriarRecursoAsync(escopo.ServiceProvider, prazo, inscricao, convocados.Chamada.Id, SentidoDoMotivo.Favoravel);
        _relogio.ParaNo(prazo.FimExclusivo.AddSeconds(1));
        int atosAntes = await ContarAtosAsync();
        Result<AtoPublicadoDto> definitivo = await _publicacao.PublicarDefinitivoAsync(convocados.Chamada.Id);
        definitivo.Errors.Select(static erro => erro.Error.Code).Should().Equal(AtoDoProcessoErrorCodes.RecursosSemJulgamento);
        await ConferirAusenciaDoDefinitivoAsync(atosAntes);
    }

    [Fact(DisplayName = "A decisão do recurso só aparece na consulta após a publicação do definitivo da chamada")]
    public async Task Consultar_RecursoDecidido_MostraDecisaoAposDefinitivo()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        (CenarioDoJulgamentoEmCurso recurso, PrazoDeRecurso prazo, Guid chamada) = await PrepararRecursoAsync(escopo.ServiceProvider);
        Guid julgamento = await recurso.AbrirEDecidirAsync();
        await ConferirDecisoesPublicadasAsync(recurso, null);
        _relogio.ParaNo(prazo.FimExclusivo.AddSeconds(1));
        Result<AtoPublicadoDto> definitivo = await _publicacao.PublicarDefinitivoAsync(chamada);
        definitivo.IsSuccess.Should().BeTrue(definitivo.Error?.Message);
        await ConferirDecisoesPublicadasAsync(recurso, julgamento);
    }

    private async Task<(CenarioDoJulgamentoEmCurso Recurso, PrazoDeRecurso Prazo, Guid Chamada)> PrepararRecursoAsync(IServiceProvider servicos)
    {
        InscricaoDoRecurso inscricao = await InscreverAsync(servicos);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(1, inscricao.Id);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        PrazoDeRecurso prazo = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>().AsNoTracking()
            .SingleAsync(item => item.AtoId == preliminar.Value!.AtoId));
        CenarioDoJulgamentoEmCurso recurso = await CriarRecursoAsync(servicos, prazo, inscricao, convocados.Chamada.Id, SentidoDoMotivo.Favoravel);
        return (recurso, prazo, convocados.Chamada.Id);
    }

    private async Task ConferirDecisoesPublicadasAsync(CenarioDoJulgamentoEmCurso recurso, Guid? julgamento)
    {
        await using UniPlusDbContext contexto = recurso.CriarContexto();
        JulgamentosDoDefinitivoRepository repositorio = new(contexto,
            fixture.Factory.Services.GetRequiredService<IUniPlusEncryptionService>(),
            fixture.Factory.Services.GetRequiredService<IUniPlusBlindIndexService>());
        IReadOnlyList<DecisaoPublicadaDoRecurso> decisoes = await repositorio.ListarDecisoesPublicadasAsync(
            recurso.Apresentado.Id, [recurso.Apresentado.Decisoes[0].Id]);
        decisoes.Select(static decisao => decisao.JulgamentoId).Should().Equal(julgamento is null ? [] : [julgamento.Value]);
    }

    private Task<int> ContarAtosAsync() => _dados.NoBancoAsync(db => db.Set<AtoDoProcesso>()
        .CountAsync(ato => ato.ProcessoSeletivoId == _dados.Processo.Id));

    private async Task ConferirAusenciaDoDefinitivoAsync(int atosAntes)
    {
        (await ContarAtosAsync()).Should().Be(atosAntes);
        (await _dados.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>()
            .CountAsync(item => item.ProcessoSeletivoId == _dados.Processo.Id))).Should().Be(0);
    }

    private async Task<InscricaoDoRecurso> InscreverAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, _dados.Processo.Id, conta: $"conta-{Guid.NewGuid():N}");
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero).ValorEsperado();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return new(inscricao.Id, numero, comprovante.Id);
    }

    private async Task<Guid> DecidirAsync(IServiceProvider servicos, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao,
        Guid chamada, SentidoDoMotivo sentido)
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarRecursoAsync(servicos, prazo, inscricao, chamada, sentido);
        if (sentido == SentidoDoMotivo.Desfavoravel) cenario.ItensDoEdital = ["9.1"];
        return await cenario.AbrirEDecidirAsync();
    }

    private async Task<CenarioDoJulgamentoEmCurso> CriarRecursoAsync(IServiceProvider servicos, PrazoDeRecurso prazo,
        InscricaoDoRecurso inscricao, Guid chamada, SentidoDoMotivo sentido)
    {
        DbContextOptions<MonolitoDbContext> opcoes = servicos.GetRequiredService<DbContextOptions<MonolitoDbContext>>();
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaFase(_dados.Fase.TipoFaseOrigemId),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, chamada);
        return await CenarioDoJulgamentoEmCurso.CriarParaDecisaoAsync(
            () => new MonolitoDbContext(opcoes), servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>(), prazo, inscricao, decisao, sentido);
    }

    private async Task ConferirJulgamentoAsync(Guid ato, Guid chamada, Guid inscricao, Guid julgamento)
    {
        JulgamentoDoDefinitivo[] linhas = await _dados.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>().AsNoTracking()
            .Where(item => item.AtoId == ato).ToArrayAsync());
        JulgamentoDoDefinitivo linha = linhas.Should().ContainSingle().Which;
        (linha.AtoId, linha.ChamadaId, linha.InscricaoId, linha.JulgamentoId).Should().Be((ato, chamada, inscricao, julgamento));
    }
}

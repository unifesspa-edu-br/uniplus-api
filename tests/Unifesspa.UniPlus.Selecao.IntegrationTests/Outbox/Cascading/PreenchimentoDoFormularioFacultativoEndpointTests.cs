namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Data.Common;
using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class PrazoDoFormularioNoInicioDoEnvioEndpointTests
{
    private static readonly TimeSpan PrazoDaConcorrencia = TimeSpan.FromSeconds(30);
    [Fact]
    public async Task IniciarEnvio_FacultativoSemPreenchimento_CriaRascunho()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage resposta = await IniciarAsync(processo, exigencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        PreenchimentoDoFormularioRecord preenchimento = PreenchimentoFacultativo(processo);
        preenchimento.Situacao.Should().Be(SituacaoDoPreenchimento.Rascunho);
        preenchimento.FaseChave.Should().NotBeNullOrWhiteSpace();
        preenchimento.VersaoConfiguracaoId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task IniciarEnvio_OutraExigenciaDoFacultativo_ReutilizaPreenchimento()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage primeiro = await IniciarAsync(processo, exigencia);
        primeiro.StatusCode.Should().Be(HttpStatusCode.Created, await primeiro.Content.ReadAsStringAsync());
        Guid id = PreenchimentoFacultativo(processo).Id;
        Guid outraExigencia = OutraExigenciaFacultativa(processo, exigencia);
        using HttpResponseMessage segundo = await IniciarAsync(processo, outraExigencia);
        segundo.StatusCode.Should().Be(HttpStatusCode.Created, await segundo.Content.ReadAsStringAsync());
        PreenchimentoFacultativo(processo).Id.Should().Be(id);
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ApresentacoesDeDocumento
            .Count(a => a.PreenchimentoId == id).Should().Be(2);
    }

    [Fact]
    public async Task IniciarEnvio_ConcorrenciaComAdocaoDeVersao_ApenasUmaRequisicaoGrava()
    {
        (Guid processo, Guid exigencia, _) = await PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero), faseAdicional: true).WaitAsync(PrazoDaConcorrencia);
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        int revisao = RevisaoDaInscricao(processo);
        PausaNoAvancoDaRevisao direta = new();
        await using WebApplicationFactory<HostAssemblyMarker> hostDireto = HostComPausa(direta);
        await ConcorrerAsync(processo, exigencia, revisao, hostDireto, direta);
        ConferirResultadoDaConcorrencia(processo, exigencia, revisao);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComPausa(PausaNoAvancoDaRevisao pausa) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(pausa))));

    private async Task ConcorrerAsync(Guid processo, Guid exigencia, int revisao, WebApplicationFactory<HostAssemblyMarker> host,
        PausaNoAvancoDaRevisao pausa)
    {
        Task<HttpResponseMessage> primeira = IniciarAsync(processo, exigencia, host);
        try
        {
            await pausa.Aguardando.WaitAsync(PrazoDaConcorrencia);
            await ProrrogarAsync(processo).WaitAsync(PrazoDaConcorrencia);
            RevisaoDaInscricao(processo).Should().Be(revisao);
            fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
            int revisaoDaVencedora = await ConfirmarVencedoraAsync(processo, exigencia, revisao);
            pausa.Liberar();
            using HttpResponseMessage perdedora = await primeira.WaitAsync(PrazoDaConcorrencia);
            perdedora.StatusCode.Should().Be(HttpStatusCode.Conflict, await perdedora.Content.ReadAsStringAsync().WaitAsync(PrazoDaConcorrencia));
            RevisaoDaInscricao(processo).Should().Be(revisaoDaVencedora);
        }
        finally { pausa.Liberar(); }
    }

    private async Task<int> ConfirmarVencedoraAsync(Guid processo, Guid exigencia, int revisao)
    {
        using HttpResponseMessage vencedora = await IniciarAsync(processo, exigencia).WaitAsync(PrazoDaConcorrencia);
        vencedora.StatusCode.Should().Be(HttpStatusCode.Created, await vencedora.Content.ReadAsStringAsync().WaitAsync(PrazoDaConcorrencia));
        // A adoção da nova versão e o início do envio avançam a revisão uma vez cada.
        int revisaoDaVencedora = revisao + 1 + 1;
        RevisaoDaInscricao(processo).Should().Be(revisaoDaVencedora);
        return revisaoDaVencedora;
    }

    private void ConferirResultadoDaConcorrencia(Guid processo, Guid exigencia, int revisao)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo);
        inscricao.Revisao.Should().Be(revisao + 1 + 1);
        db.PreenchimentosDoFormulario.Count(p => p.InscricaoId == inscricao.Id && p.FormularioCodigo == FormulariosDoProcessoDeTeste.Habilitacao).Should().Be(1);
        db.ApresentacoesDeDocumento.Count(a => a.InscricaoId == inscricao.Id && a.ExigenciaId == exigencia).Should().Be(1);
        db.ArquivosDaApresentacao.Count(a => a.InscricaoId == inscricao.Id).Should().Be(1);
        Guid vigente = db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo)
            .OrderByDescending(v => v.NumeroVersao).Select(v => v.Id).First();
        inscricao.VersaoFormularioId.Should().Be(vigente);
    }

    [Fact]
    public async Task IniciarEnvio_PreenchimentoCriadoDepoisDaLeitura_RecusaComConflito()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        int revisao = RevisaoDaInscricao(processo);
        ColisaoDoPreenchimento concorrente = new(fixture.Factory.Services);
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(concorrente))));
        using HttpResponseMessage resposta = await IniciarAsync(processo, exigencia, host);
        string corpo = await resposta.Content.ReadAsStringAsync();
        concorrente.Gravou.Should().BeTrue();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("uniplus.selecao.documento_da_inscricao.inscricao_alterada");
        corpo.Should().Contain("\"retryable\":true");
        PreenchimentoFacultativo(processo).Id.Should().NotBeEmpty();
        RevisaoDaInscricao(processo).Should().Be(revisao);
    }

    [Fact]
    public async Task IniciarEnvio_ApresentacaoCriadaDepoisDaLeitura_RecusaSemGravacaoParcial()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        int revisao = RevisaoDaInscricao(processo);
        ColisaoDaApresentacao concorrente = new(fixture.Factory.Services);
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(concorrente))));
        using HttpResponseMessage resposta = await IniciarAsync(processo, exigencia, host);
        string corpo = await resposta.Content.ReadAsStringAsync();
        concorrente.Gravou.Should().BeTrue();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("uniplus.selecao.documento_da_inscricao.inscricao_alterada");
        corpo.Should().Contain("\"retryable\":true");
        ConferirAusenciaDeGravacaoParcial(processo, exigencia);
        RevisaoDaInscricao(processo).Should().Be(revisao);
    }

    private int RevisaoDaInscricao(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Revisao;
    }

    private void ConferirAusenciaDeGravacaoParcial(Guid processo, Guid exigencia)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        db.PreenchimentosDoFormulario.Count(p => p.InscricaoId == inscricao && p.FormularioCodigo == FormulariosDoProcessoDeTeste.Habilitacao).Should().Be(0);
        db.ApresentacoesDeDocumento.Count(a => a.InscricaoId == inscricao && a.ExigenciaId == exigencia).Should().Be(1);
        db.ArquivosDaApresentacao.Count(a => a.InscricaoId == inscricao).Should().Be(0);
    }

    [Fact]
    public async Task SalvarInscricao_RespostaDoFormularioFacultativoEmRascunho_RecusaComCodigo()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage documento = await IniciarAsync(processo, exigencia);
        documento.StatusCode.Should().Be(HttpStatusCode.Created, await documento.Content.ReadAsStringAsync());
        using HttpResponseMessage leitura = await EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using HttpResponseMessage resposta = await EnviarComoCandidatoAsync(HttpMethod.Put, processo,
            new { respostas = new { DADO_DA_HABILITACAO = "resposta" }, grupos = new { }, aceites = Array.Empty<object>() },
            true, leitura.Headers.ETag!.Tag);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.inscricao.dado_fora_do_formulario");
    }

    [Fact]
    public async Task LerInscricao_DepoisDoDocumentoFacultativo_RetornaOk()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage documento = await IniciarAsync(processo, exigencia);
        documento.StatusCode.Should().Be(HttpStatusCode.Created, await documento.Content.ReadAsStringAsync());
        using HttpResponseMessage resposta = await EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SalvarInscricao_DepoisDoDocumentoFacultativo_PreservaPreenchimentoEApresentacao()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage documento = await IniciarAsync(processo, exigencia);
        documento.StatusCode.Should().Be(HttpStatusCode.Created, await documento.Content.ReadAsStringAsync());
        Guid id = PreenchimentoFacultativo(processo).Id;
        using HttpResponseMessage leitura = await EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using HttpResponseMessage salvo = await EnviarComoCandidatoAsync(HttpMethod.Put, processo, new { respostas = new { }, grupos = new { }, aceites = Array.Empty<object>() }, true, leitura.Headers.ETag!.Tag);
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
        PreenchimentoFacultativo(processo).Id.Should().Be(id);
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ApresentacoesDeDocumento.Count(a => a.PreenchimentoId == id).Should().Be(1);
    }

    [Fact]
    public async Task EnviarInscricao_ComDocumentoFacultativo_MantemPreenchimentoEmRascunho()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        using HttpResponseMessage documento = await IniciarAsync(processo, exigencia);
        documento.StatusCode.Should().Be(HttpStatusCode.Created, await documento.Content.ReadAsStringAsync());
        await PrepararDocumentoObrigatorioAsync(processo);
        using HttpResponseMessage leitura = await EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using System.Text.Json.JsonDocument json = System.Text.Json.JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeoQueConfirma();
        using HttpResponseMessage envio = await EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        PreenchimentoFacultativo(processo).Situacao.Should().Be(SituacaoDoPreenchimento.Rascunho);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComGeoQueConfirma() =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")))));

    private async Task PrepararDocumentoObrigatorioAsync(Guid processo)
    {
        Guid exigencia;
        using (IServiceScope escopo = fixture.Factory.Services.CreateScope())
        {
            UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            exigencia = db.ProcessosSeletivos.Include(p => p.DocumentosExigidos).Single(p => p.Id == processo)
                .DocumentosExigidos.Single(e => e.Chave.Valor == "documento_inscricao").Id;
        }
        using HttpResponseMessage inicio = await IniciarAsync(processo, exigencia);
        inicio.StatusCode.Should().Be(HttpStatusCode.Created, await inicio.Content.ReadAsStringAsync());
        using System.Text.Json.JsonDocument json = System.Text.Json.JsonDocument.Parse(await inicio.Content.ReadAsStringAsync());
        Guid arquivoId = json.RootElement.GetProperty("arquivoId").GetGuid();
        await RegistrarDocumentoVerificadoAsync(arquivoId);
    }

    private async Task RegistrarDocumentoVerificadoAsync(Guid arquivoId)
    {
        await using AsyncServiceScope escopoArquivo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext dbArquivo = escopoArquivo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ArquivoDaApresentacao arquivo = await dbArquivo.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId);
        arquivo.Confirmar("\"etag\"", fixture.Factory.Relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        await dbArquivo.SaveChangesAsync();
    }

    private Guid OutraExigenciaFacultativa(Guid processo, Guid primeira)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return db.ProcessosSeletivos.Include(p => p.DocumentosExigidos).Single(p => p.Id == processo)
            .DocumentosExigidos.Single(e => e.Id != primeira && e.Chave.Valor == "outro_documento_habilitacao").Id;
    }

    private async Task<(Guid Processo, Guid Exigencia)> PrepararFacultativoAsync()
    {
        (Guid processo, Guid exigencia, _) = await PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        return (processo, exigencia);
    }

    private PreenchimentoDoFormularioRecord PreenchimentoFacultativo(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.PreenchimentosDoFormulario.Single(p => p.InscricaoId == inscricao && p.FormularioCodigo == FormulariosDoProcessoDeTeste.Habilitacao);
    }

}

internal sealed class ColisaoDoPreenchimento(IServiceProvider servicos) : SaveChangesInterceptor
{
    public bool Gravou { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        PreenchimentoDoFormularioRecord? preenchimento = eventData.Context?.ChangeTracker.Entries<PreenchimentoDoFormularioRecord>()
            .Where(e => e.State == EntityState.Added && e.Entity.FormularioCodigo == FormulariosDoProcessoDeTeste.Habilitacao)
            .Select(e => e.Entity).SingleOrDefault();
        if (preenchimento is not null && !Gravou)
        {
            await GravarConcorrenteAsync(preenchimento, cancellationToken);
            Gravou = true;
        }
        return result;
    }

    private async Task GravarConcorrenteAsync(PreenchimentoDoFormularioRecord preenchimento, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.PreenchimentosDoFormulario.Add(PreenchimentoConcorrente(preenchimento));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static PreenchimentoDoFormularioRecord PreenchimentoConcorrente(PreenchimentoDoFormularioRecord preenchimento) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        FormularioCodigo = preenchimento.FormularioCodigo,
        FaseChave = preenchimento.FaseChave,
        VersaoConfiguracaoId = preenchimento.VersaoConfiguracaoId,
        Motivo = preenchimento.Motivo,
        Situacao = preenchimento.Situacao,
        CreatedAt = preenchimento.CreatedAt,
        UpdatedAt = preenchimento.UpdatedAt,
    };
}

internal sealed class ColisaoDaApresentacao(IServiceProvider servicos) : SaveChangesInterceptor
{
    public bool Gravou { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApresentacaoDeDocumento? apresentacao = eventData.Context?.ChangeTracker.Entries<ApresentacaoDeDocumento>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .SingleOrDefault();
        if (apresentacao is not null && !Gravou)
        {
            await GravarConcorrenteAsync(apresentacao, cancellationToken);
            Gravou = true;
        }
        return result;
    }

    private async Task GravarConcorrenteAsync(ApresentacaoDeDocumento apresentacao, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == apresentacao.InscricaoId)
            .Select(p => p.Id)
            .FirstAsync(cancellationToken);
        Guid id = Guid.CreateVersion7();
        DateTimeOffset instante = new(2027, 3, 5, 12, 0, 0, TimeSpan.Zero);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.apresentacoes_de_documento
                (id, inscricao_id, preenchimento_id, exigencia_id, tipo_documento_codigo, nome_do_documento, created_at)
            VALUES ({id}, {apresentacao.InscricaoId}, {preenchimento}, {apresentacao.ExigenciaId}, {apresentacao.TipoDocumentoCodigo}, {apresentacao.NomeDoDocumento}, {instante})
            """, cancellationToken);
    }
}

internal sealed class PausaNoAvancoDaRevisao : DbCommandInterceptor
{
    private readonly TaskCompletionSource _aguardando = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _interceptou;

    public Task Aguardando => _aguardando.Task;

    public void Liberar() => _liberada.TrySetResult();

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("UPDATE selecao.inscricoes", StringComparison.OrdinalIgnoreCase)
            && command.CommandText.Contains("revisao", StringComparison.OrdinalIgnoreCase)
            && Interlocked.Exchange(ref _interceptou, 1) == 0)
        {
            _aguardando.TrySetResult();
            await _liberada.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        }
        return result;
    }
}

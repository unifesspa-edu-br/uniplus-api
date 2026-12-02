namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed partial class PrazoDoFormularioNoInicioDoEnvioEndpointTests
{
    [Fact]
    public async Task IniciarEnvio_VersaoNovaERecusas_PreservaInscricao()
    {
        (Guid processo, Guid exigencia) = await PrepararComRetificacaoAsync();
        EstadoDaInscricao antes = LerEstado(processo);
        VersaoDivulgada(processo).Should().NotBe(antes.Versao);
        using HttpResponseMessage prazo = await _apoioProcesso.IniciarAsync(processo, exigencia);
        prazo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await prazo.Content.ReadAsStringAsync());
        LerEstado(processo).Should().Be(antes);
        using HttpResponseMessage inexistente = await _apoioProcesso.IniciarAsync(processo, Guid.CreateVersion7());
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound, await inexistente.Content.ReadAsStringAsync());
        LerEstado(processo).Should().Be(antes);
    }

    [Fact]
    public async Task IniciarEnvio_FalhaNaGravacaoDepoisDeAtualizar_DescartaAlteracoes()
    {
        (Guid processo, Guid exigencia) = await PrepararComRetificacaoAsync();
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        EstadoDaInscricao antes = LerEstado(processo);
        FalhaNaGravacaoDoEnvio falha = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComFalha(falha);
        using HttpResponseMessage resposta = await _apoioProcesso.IniciarAsync(processo, exigencia, host);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, await resposta.Content.ReadAsStringAsync());
        falha.Interceptou.Should().BeTrue();
        LerEstado(processo).Should().Be(antes);
        ConferirSemNovosDocumentos(processo);
    }

    private async Task<(Guid Processo, Guid Exigencia)> PrepararComRetificacaoAsync()
    {
        (Guid processo, Guid exigencia, _) = await _apoioProcesso.PrepararAsync(
            new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero), faseAdicional: true);
        await ProrrogarAsync(processo);
        fixture.Factory.Relogio.ParaNo(Dia11);
        return (processo, exigencia);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComFalha(FalhaNaGravacaoDoEnvio falha) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(falha))));

    private Guid VersaoDivulgada(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid ato = db.CertamesDivulgados.Single(c => c.Id == processo).AtoCriadorId;
        return db.VersoesConfiguracao.Single(v => v.ProcessoSeletivoId == processo && v.AtoCriadorId == ato).Id;
    }

    private EstadoDaInscricao LerEstado(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo);
        string respostas = Resumo(db.RespostasDaInscricao.Where(r => r.InscricaoId == inscricao.Id).OrderBy(r => r.Id).ToList());
        string grupos = Resumo(db.OcorrenciasDeGrupoDaInscricao.Where(g => g.InscricaoId == inscricao.Id).OrderBy(g => g.Id).ToList());
        return new(inscricao.VersaoFormularioId, inscricao.Revisao, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId, respostas, grupos);
    }

    private static string Resumo<T>(T dados) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(dados))));

    private void ConferirSemNovosDocumentos(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        db.PreenchimentosDoFormulario.Count(p => p.InscricaoId == inscricao && p.FormularioCodigo == "HABILITACAO").Should().Be(0);
        db.ApresentacoesDeDocumento.Count(a => a.InscricaoId == inscricao).Should().Be(0);
        db.ArquivosDaApresentacao.Count(a => a.InscricaoId == inscricao).Should().Be(0);
    }

    private sealed record EstadoDaInscricao(Guid Versao, int Revisao, Guid? Primeira, Guid? Segunda, string Respostas, string Grupos);

    [Fact]
    public async Task IniciarEnvio_ConcorrenciaERepeticaoDaChave_RetornaConflitoSemErroInterno()
    {
        (Guid processo, Guid exigencia) = await PrepararFacultativoAsync();
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComPausa(pausa);
        string chave = Guid.CreateVersion7().ToString("N");
        Task<HttpResponseMessage> primeira = IniciarComChaveAsync(processo, exigencia, chave, host);
        try
        {
            await ConferirConflitoERepeticaoAsync(processo, exigencia, chave, host, pausa, primeira);
        }
        finally
        {
            pausa.Liberar();
        }
    }

    private async Task ConferirConflitoERepeticaoAsync(Guid processo, Guid exigencia, string chave,
        WebApplicationFactory<HostAssemblyMarker> host, PausaNoAvancoDaRevisao pausa, Task<HttpResponseMessage> primeira)
    {
        await pausa.Aguardando.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        using HttpResponseMessage vencedora = await _apoioProcesso.IniciarAsync(processo, exigencia).WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        vencedora.StatusCode.Should().Be(HttpStatusCode.Created, await vencedora.Content.ReadAsStringAsync());
        pausa.Liberar();
        using HttpResponseMessage conflito = await primeira.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        string corpo = await conflito.Content.ReadAsStringAsync();
        conflito.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("uniplus.selecao.documento_da_inscricao.inscricao_alterada");
        await ConferirRepeticaoAsync(processo, exigencia, chave, host);
    }

    private static async Task ConferirRepeticaoAsync(Guid processo, Guid exigencia, string chave, WebApplicationFactory<HostAssemblyMarker> host)
    {
        using HttpResponseMessage repeticao = await IniciarComChaveAsync(processo, exigencia, chave, host).WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        // O 409 sem gravação libera a reserva; a repetição executa e a resposta 201 fica guardada.
        string corpoRepeticao = await repeticao.Content.ReadAsStringAsync();
        repeticao.StatusCode.Should().Be(HttpStatusCode.Created, corpoRepeticao);
        using HttpResponseMessage replay = await IniciarComChaveAsync(processo, exigencia, chave, host).WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        (await replay.Content.ReadAsStringAsync()).Should().Be(corpoRepeticao);
    }

    private static async Task<HttpResponseMessage> IniciarComChaveAsync(
        Guid processo, Guid exigencia, string chave, WebApplicationFactory<HostAssemblyMarker> host)
    {
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processo}/inscricao/documentos/envios", UriKind.Relative));
        ApoioDoProcessoParaEnvioDeDocumento.PrepararHeaders(pedido, false, "");
        pedido.Headers.Remove("Idempotency-Key");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        pedido.Content = JsonContent.Create(new { exigenciaId = exigencia, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 });
        return await client.SendAsync(pedido);
    }
}

internal sealed class FalhaNaGravacaoDoEnvio : SaveChangesInterceptor
{
    public bool Interceptou { get; private set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        bool arquivo = eventData.Context?.ChangeTracker.Entries<Unifesspa.UniPlus.Selecao.Domain.Entities.ArquivoDaApresentacao>()
            .Any(e => e.State == EntityState.Added) == true;
        if (arquivo)
        {
            Interceptou = true;
            throw new DbUpdateConcurrencyException("Conflito simulado na gravação do envio.");
        }
        return ValueTask.FromResult(result);
    }
}

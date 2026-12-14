namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Data.Common;
using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class ApoioDaInscricaoEnviadaNoEndpoint(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    internal static readonly TimeSpan PrazoDaConcorrencia = TimeSpan.FromSeconds(30);

    internal ApoioDoProcessoParaEnvioDeDocumento Processo { get; } = new(fixture);

    internal WebApplicationFactory<HostAssemblyMarker> HostComPausa(PausaNoAvancoDaRevisao pausa) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(pausa))));

    internal WebApplicationFactory<HostAssemblyMarker> HostComGeoQueConfirma() =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
                .ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")))));

    internal async Task PrepararDocumentoObrigatorioAsync(Guid processo)
    {
        Guid exigencia;
        using (IServiceScope escopo = fixture.Factory.Services.CreateScope())
        {
            UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            exigencia = db.ProcessosSeletivos.Include(p => p.DocumentosExigidos).Single(p => p.Id == processo)
                .DocumentosExigidos.Single(e => e.Chave.Valor == "documento_inscricao").Id;
        }
        using HttpResponseMessage inicio = await Processo.IniciarAsync(processo, exigencia);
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
        arquivo.RegistrarVerificado(1024, HashDoArquivo(arquivoId), FormatoPermitido.Pdf).Should().BeTrue();
        await dbArquivo.SaveChangesAsync();
    }

    internal static string HashDoArquivo(Guid arquivoId) => "aaaaaaaa" + arquivoId.ToString("N") + new string('a', 24);

    internal async Task<Guid> IniciarEConfirmarCorrecaoAsync(Guid processo, Guid exigencia)
    {
        using HttpResponseMessage inicio = await Processo.IniciarAsync(processo, exigencia);
        using JsonDocument iniciado = JsonDocument.Parse(await inicio.Content.ReadAsStringAsync());
        Guid arquivoId = iniciado.RootElement.GetProperty("arquivoId").GetGuid();
        using HttpResponseMessage confirmacao = await EnviarAoArquivoAsync(HttpMethod.Post, processo, $"envios/{arquivoId}/confirmacao", new { etag = "\"etag\"" });
        string corpo = await confirmacao.Content.ReadAsStringAsync();
        confirmacao.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument confirmado = JsonDocument.Parse(corpo);
        confirmado.RootElement.GetProperty("daCorrecaoPendente").GetBoolean().Should().BeTrue();
        return arquivoId;
    }

    internal async Task VerificarArquivoAsync(Guid arquivoId)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ArquivoDaApresentacao arquivo = db.ArquivosDaApresentacao.Single(a => a.Id == arquivoId);
        arquivo.RegistrarVerificado(1024, HashDoArquivo(arquivoId), FormatoPermitido.Pdf).Should().BeTrue();
        await db.SaveChangesAsync();
    }

    internal async Task<HttpResponseMessage> EnviarAoArquivoAsync(HttpMethod metodo, Guid processo, string sufixo, object? corpo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri($"/api/selecao/processos-seletivos/{processo}/inscricao/documentos/{sufixo}", UriKind.Relative));
        ApoioDoProcessoParaEnvioDeDocumento.PrepararHeaders(pedido, false, "");
        if (metodo == HttpMethod.Get)
            pedido.Headers.Accept.ParseAdd("application/vnd.uniplus.acesso-arquivo-do-candidato.v1+json");
        if (corpo is not null)
            pedido.Content = System.Net.Http.Json.JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }

    internal async Task<(Guid Processo, Guid Exigencia)> PrepararInscricaoEnviadaAsync(int arquivos = 1)
    {
        (Guid processo, _, Guid exigencia) = await Processo.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        for (int i = 0; i < arquivos; i++)
            await PrepararDocumentoObrigatorioAsync(processo);
        using HttpResponseMessage leitura = await Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeoQueConfirma();
        using HttpResponseMessage envio = await Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        return (processo, exigencia);
    }

    internal string ConteudoEnviado(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo);
        return JsonSerializer.Serialize(new
        {
            inscricao.VersaoFormularioId,
            inscricao.OfertaCursoId,
            inscricao.OfertaCursoSegundaOpcaoId,
            Respostas = db.RespostasDaInscricao.Where(r => r.InscricaoId == inscricao.Id).OrderBy(r => r.Id).ToList(),
            Grupos = db.OcorrenciasDeGrupoDaInscricao.Where(g => g.InscricaoId == inscricao.Id).OrderBy(g => g.Id).ToList(),
            Enviado = db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao.Id).OrderBy(p => p.Id).ToList(),
            Comprovantes = db.ComprovantesInscricao.Where(c => c.InscricaoId == inscricao.Id).OrderBy(c => c.Id).ToList()
        });
    }

    internal void ConferirArquivoDaCorrecao(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        Guid correcao = db.CorrecoesPendentes.Single(c => c.InscricaoId == inscricao).Id;
        Guid documento = db.ApresentacoesDaCorrecaoPendente.Single(d => d.CorrecaoPendenteId == correcao).Id;
        db.ArquivosDaApresentacao.Count(a => a.ApresentacaoDaCorrecaoPendenteId == documento).Should().Be(1);
    }

    internal Task<HttpResponseMessage> RetirarAsync(Guid processo, Guid arquivo) =>
        EnviarAoArquivoAsync(HttpMethod.Delete, processo, $"arquivos/{arquivo}", null);

    internal Guid ArquivoEnviado(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.ArquivosDaApresentacao.Single(a => a.InscricaoId == inscricao && a.ApresentacaoId != null).Id;
    }

    internal IReadOnlyList<Guid> ArquivosEnviados(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.ArquivosDaApresentacao.Where(a => a.InscricaoId == inscricao && a.ApresentacaoId != null).Select(a => a.Id).ToList();
    }

    internal string EstadoDoArquivo(Guid arquivo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return JsonSerializer.Serialize(db.ArquivosDaApresentacao.AsNoTracking().Single(a => a.Id == arquivo));
    }

    internal string ChaveDoArquivo(Guid arquivo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return db.ArquivosDaApresentacao.Single(a => a.Id == arquivo).ChaveDefinitivaPrevista;
    }

}

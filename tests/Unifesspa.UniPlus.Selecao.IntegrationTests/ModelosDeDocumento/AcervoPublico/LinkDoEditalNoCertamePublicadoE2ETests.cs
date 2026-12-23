namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ModelosDeDocumento.AcervoPublico;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O edital publicado, na abertura e na retificação, é baixado anonimamente pelo link do certame.</summary>
[Collection(AcervoPublicoE2ECollection.Name)]
public sealed class LinkDoEditalNoCertamePublicadoE2ETests(AcervoPublicoE2EFixture fixture)
{
    private static readonly byte[] PdfDoEdital = "%PDF-1.4\n% edital\n%%EOF\n"u8.ToArray();
    private static readonly byte[] PdfDaRetificacao = "%PDF-1.4\n% edital de retificacao\n%%EOF\n"u8.ToArray();

    [Fact(DisplayName = "Publicado o edital, o link no certame público baixa anonimamente o arquivo")]
    public async Task LinkDoEdital_BaixaAnonimamenteOArquivoPublicado()
    {
        AcervoPublicoApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        (Guid processoId, Guid documentoEditalId) = await SemearProcessoAsync(api, fixture.Armazenamento);
        using HttpClient client = api.CreateClient();
        await PublicarComSucessoAsync(client, processoId, documentoEditalId);
        Guid abertura = await AtoDaVersaoVigenteAsync(api, processoId);
        await AtoNoRegistroCentral.LerAsync(api, abertura);
        Uri link = await LinkDoEditalDivulgadoAsync(client, processoId, abertura);
        await ConferirDownloadAnonimoAsync(link, PdfDoEdital);
    }

    [Fact(DisplayName = "Retificado o edital, o link no certame público baixa anonimamente o arquivo da retificação, e o da abertura continua no ar")]
    public async Task LinkDoEdital_DepoisDaRetificacao_BaixaAnonimamenteOArquivoNovo()
    {
        AcervoPublicoApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        (Guid processoId, Guid documentoEditalId) = await SemearProcessoAsync(api, fixture.Armazenamento);
        using HttpClient client = api.CreateClient();
        await PublicarComSucessoAsync(client, processoId, documentoEditalId);
        Uri linkDaAbertura = await LinkDoEditalDivulgadoAsync(client, processoId, await AtoDaVersaoVigenteAsync(api, processoId));

        await RetificarComSucessoAsync(client, processoId, await SemearEditalDaRetificacaoAsync(api, fixture.Armazenamento, processoId));

        Uri linkDaRetificacao = await LinkDoEditalDivulgadoAsync(client, processoId, await AtoDaVersaoVigenteAsync(api, processoId));
        await ConferirDownloadAnonimoAsync(linkDaRetificacao, PdfDaRetificacao);
        await ConferirDownloadAnonimoAsync(linkDaAbertura, PdfDoEdital);
    }

    private static async Task PublicarComSucessoAsync(HttpClient client, Guid processoId, Guid documentoEditalId)
    {
        using HttpResponseMessage publicacao = await PublicarAsync(client, processoId, documentoEditalId);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
    }

    private static async Task RetificarComSucessoAsync(HttpClient client, Guid processoId, Guid documentoEditalId)
    {
        object corpo = new
        {
            motivo = "Correção do prazo de inscrição",
            numero = "002/2027",
            documentoEditalId,
            ato = CriarAto(DadosDoAtoDeTeste.TipoRetificacao),
        };
        using HttpResponseMessage retificacao = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processoId, corpo);
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
    }

    private static async Task ConferirDownloadAnonimoAsync(Uri link, byte[] esperado)
    {
        using HttpClient anonimo = new();
        (await anonimo.GetByteArrayAsync(link)).Should().Equal(esperado);
    }

    private static async Task<(Guid ProcessoId, Guid DocumentoEditalId)> SemearProcessoAsync(
        AcervoPublicoApiFactory api, ArmazenamentoVerificadoDeTeste armazenamento)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = $"PS com edital no acervo {Guid.CreateVersion7()}" });
        DocumentoAPublicar documento = CriarEditalConfirmado(processo.Id, PdfDoEdital);
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        await armazenamento.GravarVerificadoAsync(documento.ObjectKeyConfirmado!, PdfDoEdital, TiposDeMidiaDeArquivo.Pdf);
        return (processo.Id, documento.Id);
    }

    private static async Task<Guid> SemearEditalDaRetificacaoAsync(
        AcervoPublicoApiFactory api, ArmazenamentoVerificadoDeTeste armazenamento, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = CriarEditalConfirmado(processoId, PdfDaRetificacao);
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        await armazenamento.GravarVerificadoAsync(documento.ObjectKeyConfirmado!, PdfDaRetificacao, TiposDeMidiaDeArquivo.Pdf);
        return documento.Id;
    }

    private static DocumentoAPublicar CriarEditalConfirmado(Guid processoId, byte[] pdf)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        string hash = Convert.ToHexStringLower(SHA256.HashData(pdf));
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(pdf.Length, hash, TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }

    private static async Task<HttpResponseMessage> PublicarAsync(HttpClient client, Guid processoId, Guid documentoEditalId)
    {
        using HttpRequestMessage request = CriarPedidoDePublicacao(processoId, documentoEditalId);
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage CriarPedidoDePublicacao(Guid processoId, Guid documentoEditalId)
    {
        return new HttpRequestMessage(
            HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/publicacao", UriKind.Relative))
        {
            Content = JsonContent.Create(new
            {
                numero = "001/2027",
                documentoEditalId,
                ato = CriarAto(DadosDoAtoDeTeste.TipoAbertura),
            }),
        };
    }

    private static object CriarAto(string tipo) => new
    {
        orgao = "CEPS",
        serie = "EDITAL",
        ano = 2027,
        dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        assinante = "Diretor do CEPS",
        tipoAtoCodigo = tipo,
    };

    private static async Task<Guid> AtoDaVersaoVigenteAsync(AcervoPublicoApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao)
            .Select(v => v.AtoCriadorId)
            .FirstAsync();
    }

    /// <summary>
    /// O link do edital do ato no contrato público do certame, lido sem credencial. A divulgação chega pela fila depois do
    /// registro do ato: por alguns instantes o certame pode responder 404 ou ainda mostrar o ato anterior.
    /// </summary>
    private static async Task<Uri> LinkDoEditalDivulgadoAsync(HttpClient client, Guid processoId, Guid atoId)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        while (true)
        {
            using HttpResponseMessage resposta = await client.GetAsync(new Uri($"/api/selecao/certames/{processoId}", UriKind.Relative));
            Uri? link = resposta.StatusCode == HttpStatusCode.OK ? await LinkDoEditalDoAtoAsync(resposta, atoId) : null;
            if (link is not null)
            {
                return link;
            }

            DateTimeOffset.UtcNow.Should().BeBefore(limite, "a cópia dos documentos ao acervo público não terminou depois da publicação");
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
    }

    private static async Task<Uri?> LinkDoEditalDoAtoAsync(HttpResponseMessage resposta, Guid atoId)
    {
        using JsonDocument certame = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        string? link = certame.RootElement.GetProperty("documentoEdital").GetProperty("urlDownload").GetString();
        return link is not null && certame.RootElement.GetProperty("atoCriadorId").GetGuid() == atoId ? new Uri(link) : null;
    }
}

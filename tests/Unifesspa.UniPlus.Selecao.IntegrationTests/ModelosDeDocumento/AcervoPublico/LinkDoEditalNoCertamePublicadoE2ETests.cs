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

/// <summary>O edital publicado é baixado anonimamente pelo link do certame.</summary>
[Collection(AcervoPublicoE2ECollection.Name)]
public sealed class LinkDoEditalNoCertamePublicadoE2ETests(AcervoPublicoE2EFixture fixture)
{
    private static readonly byte[] PdfDoEdital = "%PDF-1.4\n% edital\n%%EOF\n"u8.ToArray();

    [Fact(DisplayName = "Publicado o edital, o link no certame público baixa anonimamente o arquivo")]
    public async Task LinkDoEdital_BaixaAnonimamenteOArquivoPublicado()
    {
        AcervoPublicoApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        (Guid processoId, Guid documentoEditalId) = await SemearProcessoAsync(api, fixture.Armazenamento);
        using HttpClient client = api.CreateClient();
        await PublicarComSucessoAsync(client, processoId, documentoEditalId);
        await AtoNoRegistroCentral.LerAsync(api, await AtoDaVersaoAsync(api, processoId));
        using JsonDocument certame = await CertameDivulgadoAsync(client, processoId);
        await ConferirDownloadDoEditalAsync(certame);
    }

    private static async Task PublicarComSucessoAsync(HttpClient client, Guid processoId, Guid documentoEditalId)
    {
        using HttpResponseMessage publicacao = await PublicarAsync(client, processoId, documentoEditalId);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
    }

    private static async Task ConferirDownloadDoEditalAsync(JsonDocument certame)
    {
        Uri url = new(certame.RootElement.GetProperty("documentoEdital").GetProperty("urlDownload").GetString()!);
        using HttpClient anonimo = new();
        (await anonimo.GetByteArrayAsync(url)).Should().Equal(PdfDoEdital);
    }

    private static async Task<(Guid ProcessoId, Guid DocumentoEditalId)> SemearProcessoAsync(
        AcervoPublicoApiFactory api, ArmazenamentoVerificadoDeTeste armazenamento)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            new OpcoesDoProcessoSeletivoPublicavel { Nome = $"PS com edital no acervo {Guid.CreateVersion7()}" });
        DocumentoAPublicar documento = CriarEditalConfirmado(processo.Id);
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        await armazenamento.GravarVerificadoAsync(documento.ObjectKeyConfirmado!, PdfDoEdital, TiposDeMidiaDeArquivo.Pdf);
        return (processo.Id, documento.Id);
    }

    private static DocumentoAPublicar CriarEditalConfirmado(Guid processoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        string hash = Convert.ToHexStringLower(SHA256.HashData(PdfDoEdital));
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(PdfDoEdital.Length, hash, TimeProvider.System).IsSuccess.Should().BeTrue();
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
                ato = CriarAto(),
            }),
        };
    }

    private static object CriarAto() => new
    {
        orgao = "CEPS",
        serie = "EDITAL",
        ano = 2027,
        dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        assinante = "Diretor do CEPS",
        tipoAtoCodigo = DadosDoAtoDeTeste.TipoAbertura,
    };

    private static async Task<Guid> AtoDaVersaoAsync(AcervoPublicoApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope scope = api.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId)
            .Select(v => v.AtoCriadorId)
            .SingleAsync();
    }

    /// <summary>
    /// O contrato público do certame, lido sem credencial. A divulgação chega pela fila depois do
    /// registro do ato, então o certame pode ainda responder 404 por alguns instantes.
    /// </summary>
    private static async Task<JsonDocument> CertameDivulgadoAsync(HttpClient client, Guid processoId)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        while (true)
        {
            using HttpResponseMessage resposta = await client.GetAsync(new Uri($"/api/selecao/certames/{processoId}", UriKind.Relative));
            JsonDocument? certame = resposta.StatusCode == HttpStatusCode.OK ? await ComEnderecoDoEditalAsync(resposta) : null;
            if (certame is not null)
            {
                return certame;
            }

            DateTimeOffset.UtcNow.Should().BeBefore(limite, "a cópia dos documentos ao acervo público não terminou depois da publicação");
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
    }

    private static async Task<JsonDocument?> ComEnderecoDoEditalAsync(HttpResponseMessage resposta)
    {
        JsonDocument certame = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        if (certame.RootElement.GetProperty("documentoEdital").GetProperty("urlDownload").ValueKind == JsonValueKind.String)
        {
            return certame;
        }

        certame.Dispose();
        return null;
    }
}

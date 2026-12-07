namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A publicação do documento avulso e da correção de um ato, de ponta a ponta contra o host real:
/// o comando grava o registro do ato do processo e envia a requisição pela fila, o Publicações
/// registra, a divulgação copia os arquivos e o ato aparece na página pública do certame.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class PublicarAtoAvulsoEndpointTests
{
    private readonly CascadingFixture _fixture;

    public PublicarAtoAvulsoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "O aviso com anexo aparece registrado na consulta administrativa e com principal e anexo na página pública; a mesma chave de idempotência não cria dois atos")]
    public async Task Aviso_ComAnexo_AparecePublicoEARepeticaoNaoCriaOutro()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid principal = await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");
        Guid anexo = await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Docx, "quadro.docx");
        string chave = Guid.CreateVersion7().ToString("N");

        Guid atoId = await PublicarAvisoComAnexoAsync(client, processoId, principal, anexo, chave);
        await AtoNoRegistroCentral.LerAsync(api, atoId);
        (await ContarAtosAsync(api, processoId, "AVISO")).Should().Be(1, "a repetição devolve a resposta guardada e não registra outro ato");
        await ExigirAvisoNaConsultaAsync(client, processoId, atoId, principal);
        await ExigirAvisoNaPaginaPublicaAsync(client, processoId, atoId);
    }

    private static async Task<Guid> PublicarAvisoComAnexoAsync(HttpClient client, Guid processoId, Guid principal, Guid anexo, string chave)
    {
        Guid atoId;
        using (HttpResponseMessage resposta = await PublicarAvisoAsync(client, processoId, principal, chave, anexos: [new { documentoId = anexo, nome = "Quadro de vagas" }]))
        {
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
            atoId = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
        }
        using HttpResponseMessage repeticao = await PublicarAvisoAsync(client, processoId, principal, chave, anexos: [new { documentoId = anexo, nome = "Quadro de vagas" }]);
        repeticao.StatusCode.Should().Be(HttpStatusCode.Created);
        (await repeticao.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid().Should().Be(atoId);
        return atoId;
    }

    private static async Task ExigirAvisoNaConsultaAsync(HttpClient client, Guid processoId, Guid atoId, Guid principal)
    {
        JsonElement ato = (await ConsultarAtosAsync(client, processoId)).Single(a => a.GetProperty("id").GetGuid() == atoId);
        ato.GetProperty("documentoPrincipal").GetProperty("documentoAPublicarId").GetGuid().Should().Be(principal);
        ato.GetProperty("anexos").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("nomeDeExibicao").GetString().Should().Be("Quadro de vagas.docx");
    }

    private static async Task ExigirAvisoNaPaginaPublicaAsync(HttpClient client, Guid processoId, Guid atoId)
    {
        JsonElement publicado = await AguardarNaPaginaPublicaAsync(client, processoId, atoId);
        JsonElement[] documentos = [.. publicado.GetProperty("documentos").EnumerateArray()];
        documentos.Select(d => d.GetProperty("papel").GetString()).Should().Equal("principal", "anexo");
        documentos[1].GetProperty("nome").GetString().Should().Be("Quadro de vagas.docx");
    }

    [Fact(DisplayName = "A errata que aponta o aviso é aceita e aparece com o motivo; a segunda errata do mesmo aviso é recusada, e a que aponta a errata é aceita")]
    public async Task Errata_CadeiaLinear()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid aviso = await PublicarEObterOAtoAsync(api, client, processoId);

        Guid errata = await PublicarPrimeiraErrataAsync(api, client, processoId, aviso);
        JsonElement naConsulta = (await ConsultarAtosAsync(client, processoId)).Single(a => a.GetProperty("id").GetGuid() == errata);
        naConsulta.GetProperty("atoCorrigidoId").GetGuid().Should().Be(aviso);
        naConsulta.GetProperty("motivoDaCorrecao").GetString().Should().Be("Data errada");
        await ExigirRecusaDeSegundaErrataAsync(api, client, processoId, aviso);
        using HttpResponseMessage daErrata = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata4.pdf"), correcao: new(errata, "Corrige a errata"));
        daErrata.StatusCode.Should().Be(HttpStatusCode.Created, "a correção seguinte aponta o ato mais recente da cadeia");
    }

    private static async Task<Guid> PublicarPrimeiraErrataAsync(CascadingApiFactory api, HttpClient client, Guid processoId, Guid aviso)
    {
        using HttpResponseMessage primeira = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata.pdf"), correcao: new(aviso, "Data errada"));
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        return (await primeira.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
    }

    private static async Task ExigirRecusaDeSegundaErrataAsync(CascadingApiFactory api, HttpClient client, Guid processoId, Guid aviso)
    {
        using HttpResponseMessage segunda = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata2.pdf"), correcao: new(aviso, "Outra"));
        await ExigirProblemaAsync(segunda, "uniplus.selecao.ato_do_processo.ato_corrigido_ja_corrigido");
    }

    [Fact(DisplayName = "Duas correções simultâneas do mesmo ato: uma é aceita e a outra recusada, sem erro de servidor")]
    public async Task CorrecoesSimultaneas_UmaVence()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid aviso = await PublicarEObterOAtoAsync(api, client, processoId);
        Guid[] documentos = [.. await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, $"errata{i}.pdf")))];

        HttpResponseMessage[] respostas = await Task.WhenAll(documentos.Select(d =>
            PublicarAvisoAsync(client, processoId, d, correcao: new(aviso, "Corrida"))));

        await ExigirResultadoDasCorrecoesAsync(respostas);
    }

    private static async Task ExigirResultadoDasCorrecoesAsync(HttpResponseMessage[] respostas)
    {
        respostas.Select(r => r.StatusCode).Count(s => s == HttpStatusCode.Created).Should().Be(1);
        respostas.Where(r => r.StatusCode != HttpStatusCode.Created).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        foreach (HttpResponseMessage resposta in respostas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.ato_corrigido_ja_corrigido");
        }

        foreach (HttpResponseMessage resposta in respostas)
        {
            resposta.Dispose();
        }
    }

    [Fact(DisplayName = "Duas publicações simultâneas com o mesmo documento: uma é aceita e a outra recusada por documento já usado")]
    public async Task PublicacoesSimultaneas_MesmoDocumento_UmaVence()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid documento = await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");

        HttpResponseMessage[] respostas = await Task.WhenAll(
            PublicarAvisoAsync(client, processoId, documento),
            PublicarAvisoAsync(client, processoId, documento));

        await ExigirUmaAceitaEUmaRecusadaAsync(respostas, "uniplus.selecao.ato_do_processo.documento_ja_usado_em_outro_ato");
        (await ContarAtosAsync(api, processoId, DadosDoAtoDeTeste.TipoAviso)).Should().Be(1);
    }

    [Fact(DisplayName = "Duas publicações simultâneas do tipo único por objeto: uma é aceita e a outra recusada por vaga ocupada")]
    public async Task PublicacoesSimultaneas_TipoUnico_UmaVence()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid[] documentos = [.. await Task.WhenAll(Enumerable.Range(0, 2).Select(i =>
            SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, $"comunicado{i}.pdf")))];

        HttpResponseMessage[] respostas = await Task.WhenAll(documentos.Select(d =>
            PublicarAvisoAsync(client, processoId, d, tipo: DadosDoAtoDeTeste.TipoAvulsoUnico)));

        await ExigirUmaAceitaEUmaRecusadaAsync(
            respostas, "uniplus.publicacoes.ato_normativo.objeto_ja_tem_ato_vivo_do_tipo", HttpStatusCode.Conflict);
        (await ContarAtosAsync(api, processoId, DadosDoAtoDeTeste.TipoAvulsoUnico)).Should().Be(1);
    }

    [Fact(DisplayName = "O ato corrigido de outro processo seletivo é recusado")]
    public async Task AtoCorrigidoDeOutroProcesso_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        (Guid outroProcessoId, _) = await PublicarEditalAsync(api, client);
        Guid avisoDoOutro = await PublicarEObterOAtoAsync(api, client, outroProcessoId);

        using HttpResponseMessage resposta = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata.pdf"), correcao: new(avisoDoOutro, "Erro"));

        await ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.ato_corrigido_de_outro_processo");
    }

    [Fact(DisplayName = "A correção sem motivo é recusada com 422 e aponta o campo do motivo")]
    public async Task CorrecaoSemMotivo_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, Guid editalAtoId) = await PublicarEditalAsync(api, client);

        using HttpResponseMessage resposta = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata.pdf"), correcao: new(editalAtoId, null));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.ato_do_processo.motivo_da_correcao_obrigatorio");
        problema.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("motivoDaCorrecao");
    }

    [Fact(DisplayName = "O edital, que congela configuração, não é corrigido por documento avulso")]
    public async Task CorrigirOEdital_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, Guid editalAtoId) = await PublicarEditalAsync(api, client);

        using HttpResponseMessage resposta = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "errata.pdf"), correcao: new(editalAtoId, "Erro"));

        await ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.ato_corrigido_de_outra_classe");
    }

    [Fact(DisplayName = "O documento já usado em outro ato do processo é recusado")]
    public async Task DocumentoJaUsado_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);
        Guid documento = await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");
        using (HttpResponseMessage primeiro = await PublicarAvisoAsync(client, processoId, documento))
        {
            primeiro.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        using HttpResponseMessage segundo = await PublicarAvisoAsync(client, processoId, documento);

        await ExigirProblemaAsync(segundo, "uniplus.selecao.ato_do_processo.documento_ja_usado_em_outro_ato");
    }

    [Fact(DisplayName = "O tipo que congela configuração não é documento avulso")]
    public async Task TipoQueCongela_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        (Guid processoId, _) = await PublicarEditalAsync(api, client);

        using HttpResponseMessage resposta = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "retificacao.pdf"), tipo: DadosDoAtoDeTeste.TipoRetificacao);

        await ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.tipo_congela_configuracao");
    }

    [Fact(DisplayName = "O processo ainda sem página pública não recebe documento avulso")]
    public async Task ProcessoSemPaginaPublica_Recusa()
    {
        (CascadingApiFactory api, HttpClient client) = await Preparar();
        Guid processoId;
        await using (AsyncServiceScope escopo = api.Services.CreateAsyncScope())
        {
            (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Sem página {Guid.CreateVersion7()}" });
            processoId = processo.Id;
        }

        using HttpResponseMessage resposta = await PublicarAvisoAsync(
            client, processoId, await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf"));

        await ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.certame_nao_divulgado");
    }

    private async Task<(CascadingApiFactory Api, HttpClient Client)> Preparar()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        return (api, api.CreateClient());
    }

    internal static Task<(Guid ProcessoId, Guid EditalAtoId)> PublicarEditalAsync(
        CascadingApiFactory api, HttpClient client, IReadOnlyList<ProdutoDaFase>? produtosDaFase = null, DateTimeOffset? fimDasInscricoes = null) =>
        PublicacaoDeAtosDeTeste.PublicarAsync(api, client, produtosDaFase, fimDasInscricoes);

    private static async Task<Guid> PublicarEObterOAtoAsync(CascadingApiFactory api, HttpClient client, Guid processoId)
    {
        Guid documento = await SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");
        using HttpResponseMessage resposta = await PublicarAvisoAsync(client, processoId, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid atoId = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
        await AtoNoRegistroCentral.LerAsync(api, atoId);
        return atoId;
    }

    internal static Task<HttpResponseMessage> PublicarAvisoAsync(
        HttpClient client,
        Guid processoId,
        Guid documentoPrincipal,
        string? chave = null,
        object[]? anexos = null,
        CorrecaoDeAto? correcao = null,
        string tipo = DadosDoAtoDeTeste.TipoAviso)
    {
        HttpRequestMessage pedido = Autenticado(HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/atos");
        pedido.Content = JsonContent.Create(new
        {
            tipoAtoCodigo = tipo,
            numero = "5/2026",
            dataDoAto = HojeEmTexto(),
            assinante = "Diretor do CEPS",
            documentoPrincipalId = documentoPrincipal,
            anexos,
            atoCorrigidoId = correcao?.AtoCorrigidoId,
            motivoDaCorrecao = correcao?.Motivo,
        });
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.CreateVersion7().ToString("N"));
        return client.SendAsync(pedido);
    }

    internal static async Task ExigirUmaAceitaEUmaRecusadaAsync(
        HttpResponseMessage[] respostas, string codigoDaRecusa, HttpStatusCode statusDaRecusa = HttpStatusCode.UnprocessableEntity)
    {
        try
        {
            respostas.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
            HttpResponseMessage recusada = respostas.Single(r => r.StatusCode != HttpStatusCode.Created);
            await ExigirProblemaAsync(recusada, codigoDaRecusa, statusDaRecusa);
        }
        finally
        {
            foreach (HttpResponseMessage resposta in respostas)
            {
                resposta.Dispose();
            }
        }
    }

    internal static async Task ExigirProblemaAsync(
        HttpResponseMessage resposta, string codigo, HttpStatusCode status = HttpStatusCode.UnprocessableEntity)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(codigo);
    }

    internal static HttpRequestMessage Autenticado(HttpMethod metodo, string rota)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return pedido;
    }

    internal static string HojeEmTexto() =>
        DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static async Task<IReadOnlyList<JsonElement>> ConsultarAtosAsync(HttpClient client, Guid processoId)
    {
        using HttpRequestMessage pedido = Autenticado(HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}/atos");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.ato-do-processo.v1+json");
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Select(static e => e.Clone())];
    }

    internal static Task<JsonElement> AguardarNaPaginaPublicaAsync(HttpClient client, Guid processoId, Guid atoId) =>
        PublicacaoDeAtosDeTeste.AguardarNaPaginaPublicaAsync(client, processoId, atoId);

    internal static async Task ExigirDivulgacaoAsync(CascadingApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        (await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().CertamesDivulgados.AsNoTracking()
            .AnyAsync(c => c.Id == processoId)).Should().BeTrue("a divulgação do certame nasce na transação da publicação do edital");
    }

    private static async Task<int> ContarAtosAsync(CascadingApiFactory api, Guid processoId, string tipo)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .CountAsync(a => a.ProcessoSeletivoId == processoId && a.TipoCodigo == tipo);
    }

    internal static async Task<Guid> SemearDocumentoAsync(CascadingApiFactory api, Guid processoId, string tipoDeMidia, string nome)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.DocumentoDeAto, nome, tipoDeMidia, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('d', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }
}

internal sealed record CorrecaoDeAto(Guid AtoCorrigidoId, string? Motivo);

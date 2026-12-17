namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class DownloadDaParteDoEnvioAoInepEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Baixar_ParteExistente_DevolveArquivoSemCpfNoDetalhe()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Guid envio = await RegistrarAsync(publicado);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/1/arquivo");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.ToString().Should().Be("text/plain; charset=utf-8");
        resposta.Content.Headers.ContentDisposition!.FileName.Should().Contain("parte-1.txt");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(PersonasDeTeste.Candidatas[0].Cpf);
        using HttpResponseMessage detalhe = await EnviarAsync(client, $"{Base(publicado)}/{envio}");
        (await detalhe.Content.ReadAsStringAsync()).Should().NotContain(PersonasDeTeste.Candidatas[0].Cpf);
    }

    [Fact]
    public async Task Baixar_ParteForaDaFaixa_DevolveMesmoErroParaZero()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Guid envio = await RegistrarAsync(publicado);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage zero = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/0/arquivo");
        using HttpResponseMessage fora = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/2/arquivo");
        zero.StatusCode.Should().Be(HttpStatusCode.NotFound);
        fora.StatusCode.Should().Be(zero.StatusCode);
        (await ErroAsync(zero)).Should().Be(await ErroAsync(fora));
    }

    [Fact]
    public async Task Baixar_EnvioAusenteOuDeOutraEdicao_RecusaComoEnvioNaoEncontrado()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Guid envio = await RegistrarAsync(publicado);
        using HttpClient client = fixture.Factory.CreateClient();
        string outraEdicao = Base(publicado).Replace($"/{Edicao}/", "/2026/", StringComparison.Ordinal);
        using HttpResponseMessage alheio = await EnviarAsync(client, $"{outraEdicao}/{envio}/partes/1/arquivo");
        using HttpResponseMessage ausente = await EnviarAsync(client, $"{Base(publicado)}/{Guid.NewGuid()}/partes/1/arquivo");
        alheio.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ausente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ErroAsync(alheio)).Codigo.Should().Be("uniplus.selecao.notas_do_enem.envio_ao_inep_nao_encontrado");
        (await ErroAsync(ausente)).Should().Be(await ErroAsync(alheio));
    }

    [Fact]
    public async Task Baixar_EnvioComMilEUmaInscricoes_DevolveDuasPartesOrdenadasESemRepeticao()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        string[] cpfs = await InscreverMilEUmaPessoasAsync(publicado);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = CriarPedidoDeGeracao(publicado);
        using HttpResponseMessage geracao = await client.SendAsync(pedido);
        geracao.StatusCode.Should().Be(HttpStatusCode.Created);
        using JsonDocument documento = JsonDocument.Parse(await geracao.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("partes").GetArrayLength().Should().Be(2);
        string envio = documento.RootElement.GetProperty("id").GetString()!;
        string[] primeira = await ConferirParteAsync(client, publicado, envio, 1, 1000);
        string[] segunda = await ConferirParteAsync(client, publicado, envio, 2, 1);
        primeira.Concat(segunda).Should().BeEquivalentTo(cpfs);
    }

    [Fact]
    public async Task Baixar_ParteInexistenteZeroOuNegativa_DevolveMesmoErro()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Guid envio = await RegistrarAsync(publicado);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage fora = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/2/arquivo");
        using HttpResponseMessage zero = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/0/arquivo");
        using HttpResponseMessage negativa = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/-1/arquivo");
        fora.StatusCode.Should().Be(HttpStatusCode.NotFound);
        zero.StatusCode.Should().Be(fora.StatusCode);
        negativa.StatusCode.Should().Be(fora.StatusCode);
        (await ErroAsync(fora)).Should().Be(("uniplus.selecao.notas_do_enem.parte_do_envio_nao_encontrada", "A parte do envio não foi encontrada"));
        (await ErroAsync(zero)).Should().Be(await ErroAsync(fora));
        (await ErroAsync(negativa)).Should().Be(await ErroAsync(fora));
    }

    private async Task<string[]> InscreverMilEUmaPessoasAsync(Publicado publicado)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IUniPlusEncryptionService criptografia = scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>();
        IUniPlusBlindIndexService indice = scope.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>();
        string[] cpfs = [.. Enumerable.Range(0, 1001).Select(CpfFicticioInvalido)];
        foreach (string cpf in cpfs)
        {
            PersonasDeTeste.PessoaFicticia pessoa = PersonasDeTeste.Candidatas[0] with { Cpf = cpf };
            await InscricoesDoEnemDeTeste.NovaInscricaoAsync(contexto, criptografia, indice,
                new(publicado.ProcessoId, pessoa, SituacaoInscricao.Enviada, Edicao));
        }
        return cpfs;
    }

    private static string CpfFicticioInvalido(int numero)
    {
        string baseDoCpf = numero.ToString("D9", System.Globalization.CultureInfo.InvariantCulture);
        int soma = baseDoCpf.Select((digito, indice) => (digito - '0') * (10 - indice)).Sum();
        int digitoValido = soma % 11 < 2 ? 0 : 11 - soma % 11;
        return $"{baseDoCpf}{(digitoValido + 1) % 10}0";
    }

    private static HttpRequestMessage CriarPedidoDeGeracao(Publicado publicado)
    {
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(Base(publicado), UriKind.Relative))
        { Content = JsonContent.Create(new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" }) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return pedido;
    }

    private static async Task<string[]> ConferirParteAsync(HttpClient client, Publicado publicado, string envio, int numero, int quantidade)
    {
        using HttpResponseMessage resposta = await EnviarAsync(client, $"{Base(publicado)}/{envio}/partes/{numero}/arquivo");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.ToString().Should().Be("text/plain; charset=utf-8");
        resposta.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        resposta.Content.Headers.ContentDisposition.FileName!.Trim('"').Should().Be($"envio-inep-enem-{Edicao}-parte-{numero}.txt");
        string[] linhas = (await resposta.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        linhas.Should().HaveCount(quantidade).And.OnlyHaveUniqueItems().And.BeInAscendingOrder(StringComparer.Ordinal);
        return linhas;
    }

    private async Task<Guid> RegistrarAsync(Publicado publicado)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(contexto,
            scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>(),
            new(publicado.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao));
        OrigemDoAtoDaBanca origem = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(scope.ServiceProvider, publicado.ProcessoId)).Origem;
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(new(publicado.ProcessoId, publicado.EtapaDoEnemId, Edicao), origem,
            CatalogoDeLeiautesDoInep.CodigoDoEnvioDoEnem, "v1", CatalogoDeLeiautesDoInep.EnemEnvioV1.Hash,
            new("conta-ficticia", null, DateTimeOffset.UnixEpoch), [inscricao]);
        contexto.GeracoesDeEnvioAoInep.Add(envio);
        await contexto.SaveChangesAsync();
        return envio.Id;
    }

    private static string Base(Publicado p) =>
        $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem/{Edicao}/envios-ao-inep";

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, string url)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(url, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        return await client.SendAsync(request);
    }

    private static async Task<(string? Codigo, string? Titulo)> ErroAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return (documento.RootElement.GetProperty("code").GetString(), documento.RootElement.GetProperty("title").GetString());
    }
}

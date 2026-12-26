namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

/// <summary>
/// O envio do arquivo de um ato pela rota da fase, por quem tem a permissão na unidade dela: pede o endereço, grava o
/// arquivo no armazenamento, confirma e recebe o resultado da verificação.
/// </summary>
internal sealed class EnvioPelaUnidadeDaFaseDeTeste(CascadingFixture fixture, MinioContainerFixture minio, string nomeDoArmazenamento)
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 ato da fase de teste"u8];

    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, nomeDoArmazenamento);

    private IServiceProvider Servicos => fixture.Factory.Services;

    public Task PrepararAsync() => _armazenamento.PrepararAsync();

    public static string Rota(Guid processoId, Guid faseId) =>
        $"/api/selecao/processos-seletivos/{processoId}/fases/{faseId}/documentos-a-publicar";

    /// <summary>A requisição de uma pessoa identificada só pela conta, com uma chave de idempotência nova quando não é informada.</summary>
    public static HttpRequestMessage Pedido(HttpMethod metodo, string contaId, string rota, object? corpo = null, string? chave = null)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative)) { Content = corpo is null ? null : JsonContent.Create(corpo) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.CreateVersion7().ToString("N"));

        return pedido;
    }

    /// <summary>A fase do item previsto na versão publicada, como a publicação dele a encontra.</summary>
    public async Task<Guid> FaseDoItemAsync(Guid processoId, Guid itemId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        UnidadeDaFase? fase = await escopo.ServiceProvider.GetRequiredService<IUnidadeDaFaseNaVersaoVigente>()
            .DoItemPrevistoAsync(processoId, itemId, CancellationToken.None);

        return fase!.FaseId;
    }

    /// <summary>Envia o arquivo para a fase do item e o devolve pronto para a publicação.</summary>
    public async Task<Guid> EnviarParaOItemAsync(string contaId, Guid processoId, Guid itemId) =>
        await EnviarAsync(contaId, Rota(processoId, await FaseDoItemAsync(processoId, itemId)));

    /// <summary>Envia o arquivo pela rota dada e o devolve verificado.</summary>
    public async Task<Guid> EnviarAsync(string contaId, string rota)
    {
        Guid documentoId = await EnviarEConfirmarAsync(contaId, rota);
        await EntregarVerificadoAsync(documentoId);

        return documentoId;
    }

    /// <summary>Inicia o envio e grava o arquivo no endereço recebido, sem confirmar.</summary>
    public async Task<(Guid DocumentoId, string ETag)> IniciarEGravarAsync(string contaId, string rota)
    {
        using HttpResponseMessage iniciado = await ComArmazenamentoAsync(
            Pedido(HttpMethod.Post, contaId, rota, new { nomeArquivo = "ato.pdf", tipoDeMidia = TiposDeMidiaDeArquivo.Pdf }));
        iniciado.StatusCode.Should().Be(HttpStatusCode.Created, await iniciado.Content.ReadAsStringAsync());
        IniciarEnvioDoDocumentoAPublicarDto envio = (await iniciado.Content.ReadFromJsonAsync<IniciarEnvioDoDocumentoAPublicarDto>())!;

        return (envio.DocumentoAPublicarId, await EnvioDoDocumentoAPublicar.EnviarAsync(envio.UrlUpload, Pdf, envio.ContentTypeExigido));
    }

    /// <summary>Envia a requisição a um host que usa o armazenamento do teste, para as rotas que assinam endereço.</summary>
    /// <param name="pedido">A requisição.</param>
    /// <param name="registro">O registro de acesso desse host; sem informar, o de teste, que o chamador não consulta.</param>
    public async Task<HttpResponseMessage> ComArmazenamentoAsync(HttpRequestMessage pedido, IRegistroOperacionalRestrito? registro = null)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComArmazenamento(registro);
        using HttpClient cliente = host.CreateClient();
        HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await resposta.Content.LoadIntoBufferAsync();

        return resposta;
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComArmazenamento(IRegistroOperacionalRestrito? registro) =>
        fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_armazenamento.Verificados));
            if (registro is not null)
            {
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(registro));
            }
        }));

    private async Task<Guid> EnviarEConfirmarAsync(string contaId, string rota)
    {
        (Guid documentoId, string etag) = await IniciarEGravarAsync(contaId, rota);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido(HttpMethod.Post, contaId, $"{rota}/{documentoId}/confirmacao", new { etag });
        using HttpResponseMessage confirmado = await cliente.SendAsync(pedido);
        confirmado.StatusCode.Should().Be(HttpStatusCode.OK, await confirmado.Content.ReadAsStringAsync());

        return documentoId;
    }

    // O verificador é outro processo, que os testes não sobem: o resultado entra pela fila em que ele o publica, e a API o
    // registra no documento.
    private async Task EntregarVerificadoAsync(Guid documentoId)
    {
        ResultadoDaVerificacaoDeArquivo verificado = new(
            documentoId, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica,
            Convert.ToHexStringLower(SHA256.HashData(Pdf)), Pdf.LongLength, FormatoDoArquivo.Pdf);
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .EndpointFor(FilasDaVerificacao.ResultadosDocumentosAPublicar).SendAsync(verificado);
        await EsperaPorCondicao.AguardarAsync(
            token => EstaConfirmadoAsync(documentoId, token),
            TimeSpan.FromSeconds(30),
            () => Task.FromResult($"O resultado da verificação do documento {documentoId} não foi registrado."));
    }

    private async Task<bool> EstaConfirmadoAsync(Guid documentoId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking()
            .AnyAsync(d => d.Id == documentoId && d.Situacao == StatusArquivoEnviado.Confirmado, cancellationToken);
    }
}

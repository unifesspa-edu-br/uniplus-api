namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>Consulta e abertura do assinado usado na publicação.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDoDocumentoDepoisDaPublicacaoEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 documento fictício assinado"u8];
    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, "consulta-apos-publicacao");
    private WebApplicationFactory<HostAssemblyMarker>? _host;
    private WebApplicationFactory<HostAssemblyMarker> Host => _host ?? throw new InvalidOperationException("Servidor não iniciado.");

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await _armazenamento.PrepararAsync();
        await _armazenamento.GravarVerificadoAsync("preparo", Pdf, "application/pdf");
        _host = DocumentoPelaRotaDeTeste.CriarHost(fixture).WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_armazenamento.Verificados))));
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
    }

    public async Task DisposeAsync() => await Host.DisposeAsync();

    [Theory(DisplayName = "Depois da publicação, a consulta e a abertura usam o assinado publicado mesmo após a verificação de outro envio")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsultarEAbrir_VerificacaoDepoisDaPublicacao_MantemAssinadoPublicado(bool aceito)
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, Host);
        CenarioDoAssinadoPelaRota cenario = new(fixture, Host, rotas, _armazenamento.Verificados);
        await cenario.PrepararAsync(DateTimeOffset.UtcNow, "Espera");
        Par[] assinados = await ReceberAssinadosAsync(rotas, cenario);
        Guid anterior = assinados.Single(par => par.ArquivoId == cenario.ArquivoId).AssinadoId;
        Guid posterior = await EnviarAsync(cenario, cenario.Rota);
        await PublicarAsync(rotas, cenario, assinados);
        await RegistrarResultadoAsync(posterior, aceito);
        await ConferirConsultaAsync(rotas, cenario, anterior, posterior);
        await ConferirAberturaAsync(cenario, anterior, posterior);
    }

    private async Task<Par[]> ReceberAssinadosAsync(DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario)
    {
        JsonElement consulta = await rotas.ObterAsync(cenario.DocumentoId);
        Guid[] pdfs = [.. consulta.GetProperty("arquivos").EnumerateArray()
            .Where(static arquivo => arquivo.GetProperty("formato").GetProperty("codigo").GetString() == "PDF")
            .Select(static arquivo => arquivo.GetProperty("id").GetGuid())];
        pdfs.Should().HaveCount(2);
        List<Par> assinados = [];
        foreach (Guid pdf in pdfs)
        {
            string rota = $"{rotas.Rota}/{cenario.DocumentoId}/arquivos/{pdf}/assinado";
            Guid id = await EnviarAsync(cenario, rota);
            await GravarEConfirmarAsync(cenario, id);
            assinados.Add(new(pdf, id));
        }
        return [.. assinados];
    }

    private static async Task<Guid> EnviarAsync(CenarioDoAssinadoPelaRota cenario, string rota)
    {
        Guid id = (await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        JsonElement resposta = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{rota}/{id}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.OK);
        resposta.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
        return id;
    }

    private async Task GravarEConfirmarAsync(CenarioDoAssinadoPelaRota cenario, Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoAPublicar arquivo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .Set<DocumentoAPublicar>().SingleAsync(item => item.Id == id);
        await _armazenamento.GravarVerificadoAsync(arquivo.ChaveDefinitivaPrevista, Pdf, "application/pdf");
        await cenario.ConfirmarVerificacaoAsync(id, Pdf);
    }

    private async Task PublicarAsync(DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario, Par[] assinados)
    {
        Guid principal = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, rotas.ProcessoId,
            TiposDeMidiaDeArquivo.Pdf, "ato-ficticio.pdf");
        using HttpClient cliente = Host.CreateClient();
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{rotas.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Resultado.Id}/publicacoes");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new
        {
            numero = "7/2026",
            dataDoAto = PublicarAtoAvulsoEndpointTests.HojeEmTexto(),
            documentoPrincipalId = principal,
            assinante = (string?)null,
            politicaDeDivulgacaoConfirmada = true,
            documentoDoResultadoId = cenario.DocumentoId,
            arquivosAssinados = assinados
        });
        await CorpoAsync(await cliente.SendAsync(pedido), HttpStatusCode.Created);
    }

    private async Task RegistrarResultadoAsync(Guid id, bool aceito)
    {
        ResultadoDaVerificacaoDeArquivo resultado = aceito
            ? new(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, new string('a', 64), 2048, FormatoDoArquivo.Pdf) { InicioConferido = true }
            : new(id, VeredictoDaVerificacao.Recusado, MotivoDaRecusa.FormatoNaoCorresponde, null, null, null);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler.Handle(resultado,
            escopo.ServiceProvider.GetRequiredService<IDocumentoAPublicarRepository>(), escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>(),
            escopo.ServiceProvider.GetRequiredService<IUnitOfWork>(), TimeProvider.System, NullLogger.Instance, default);
        await transacao.CommitAsync();
        DocumentoAPublicar arquivo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<DocumentoAPublicar>().SingleAsync(item => item.Id == id);
        arquivo.Situacao.Should().Be(aceito ? StatusArquivoEnviado.Confirmado : StatusArquivoEnviado.Recusado);
    }

    private static async Task ConferirConsultaAsync(DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario, Guid anterior, Guid posterior)
    {
        JsonElement consulta = await rotas.ObterAsync(cenario.DocumentoId);
        JsonElement arquivo = consulta.GetProperty("arquivos").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == cenario.ArquivoId);
        arquivo.GetProperty("assinado").GetProperty("id").GetGuid().Should().Be(anterior).And.NotBe(posterior);
        arquivo.GetProperty("assinadoConfirmado").GetProperty("id").GetGuid().Should().Be(anterior).And.NotBe(posterior);
    }

    private static async Task ConferirAberturaAsync(CenarioDoAssinadoPelaRota cenario, Guid anterior, Guid posterior)
    {
        JsonElement acesso = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{anterior}/acesso"), HttpStatusCode.OK);
        acesso.GetProperty("url").GetString().Should().NotBeNullOrWhiteSpace();
        JsonElement recusa = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{posterior}/acesso"), HttpStatusCode.UnprocessableEntity);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.arquivo_apagado");
    }

    private sealed record Par(Guid ArquivoId, Guid AssinadoId);
}

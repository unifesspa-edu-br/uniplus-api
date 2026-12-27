namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>Recebimento e abertura do documento assinado pelas rotas.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class AssinadoDoResultadoEnvioEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 documento fictício assinado"u8];
    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, "assinado-resultado");
    private WebApplicationFactory<HostAssemblyMarker>? _host;
    private WebApplicationFactory<HostAssemblyMarker> Host => _host ?? throw new InvalidOperationException("Host não iniciado.");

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

    [Fact(DisplayName = "O envio do assinado espera a liberação do processo e é iniciado")]
    public async Task Iniciar_ProcessoTravado_EsperaELiberaOEnvio()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = EsperaPelaTravaNoHost.Derivar(Host);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        CenarioDoAssinadoPelaRota cenario = new(fixture, host, rotas, _armazenamento.Verificados);
        await cenario.PrepararAsync(DateTimeOffset.UtcNow);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(rotas.ProcessoId);
        Task<HttpResponseMessage> envio = cenario.EnviarAsync(HttpMethod.Post, cenario.Rota);
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, ((NpgsqlConnection)banco.Database.GetDbConnection()).ProcessID, "selecao.processos_seletivos");
        envio.IsCompleted.Should().BeFalse();
        await transacao.CommitAsync();
        using HttpResponseMessage resposta = await envio;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "O arquivo enviado e confirmado aparece na consulta e pode ser aberto")]
    public async Task Receber_ArquivoAssinado_ConsultaEAbre()
    {
        CenarioDoAssinadoPelaRota cenario = await CriarAsync(DateTimeOffset.UtcNow);
        JsonElement inicio = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, cenario.Rota), HttpStatusCode.Created);
        Guid id = inicio.GetProperty("id").GetGuid();
        string url = inicio.GetProperty("urlUpload").GetString() ?? throw new InvalidOperationException("Endereço não informado.");
        string etag = await EnvioDoDocumentoAPublicar.EnviarAsync(new Uri(url), Pdf);
        JsonElement confirmacao = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/{id}/confirmacao", new { etag }), HttpStatusCode.OK);
        confirmacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
        await ConcluirVerificacaoAsync(cenario, id);
        JsonElement consulta = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, EnderecoDoDocumento(cenario)), HttpStatusCode.OK);
        consulta.GetProperty("arquivos")[0].GetProperty("assinadoConfirmado").GetProperty("id").GetGuid().Should().Be(id);
        JsonElement acesso = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{id}/acesso"), HttpStatusCode.OK);
        using HttpClient cliente = new();
        string urlDeLeitura = acesso.GetProperty("url").GetString() ?? throw new InvalidOperationException("Endereço não informado.");
        (await cliente.GetByteArrayAsync(new Uri(urlDeLeitura))).Should().Equal(Pdf);
    }

    [Fact(DisplayName = "O assinado de outro processo não é confirmado nem aberto")]
    public async Task ConfirmarEAbrir_AssinadoDeOutroProcesso_RecusaComoInexistente()
    {
        CenarioDoAssinadoPelaRota cenario = await CriarAsync(DateTimeOffset.UtcNow);
        Guid assinado = await cenario.IniciarAsync();
        await GravarEmOutroProcessoAsync(assinado);

        JsonElement confirmacao = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/{assinado}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.NotFound);
        JsonElement acesso = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{assinado}/acesso"), HttpStatusCode.NotFound);

        confirmacao.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        acesso.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    private async Task GravarEmOutroProcessoAsync(Guid assinadoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid outro = Guid.CreateVersion7();

        (await banco.Database.ExecuteSqlAsync($"UPDATE selecao.documentos_a_publicar SET processo_seletivo_id = {outro} WHERE id = {assinadoId}"))
            .Should().Be(1);
    }

    [Fact(DisplayName = "O envio do assinado é recusado quando os dados do documento mudam")]
    public async Task Iniciar_DadosMudaram_RecusaSemGravarAssinado()
    {
        CenarioDoAssinadoPelaRota cenario = await CriarAsync(DateTimeOffset.UtcNow);
        int anteriores = await cenario.ContarAssinadosAsync();
        await cenario.AlterarDadosAsync();

        JsonElement recusa = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, cenario.Rota), HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.documento_desatualizado");
        (await cenario.ContarAssinadosAsync()).Should().Be(anteriores);
    }

    [Theory(DisplayName = "A publicação com cálculo impede o envio; sem cálculo permite receber o assinado")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Iniciar_PublicacaoComOuSemCalculo_AplicaARegra(bool comCalculo)
    {
        CenarioDoAssinadoPelaRota cenario = await CriarAsync(DateTimeOffset.UtcNow);
        Guid pendente = await cenario.IniciarAsync();
        await cenario.PublicarAsync(comCalculo);
        using HttpResponseMessage resposta = await cenario.EnviarAsync(HttpMethod.Post, cenario.Rota);
        // Sem cálculo, a publicação anterior não tem lista gerada a comparar e pode receber o arquivo assinado.
        JsonElement corpo = await CorpoAsync(resposta, comCalculo ? HttpStatusCode.Conflict : HttpStatusCode.Created);
        if (comCalculo) corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.resultado_ja_publicado");
        else corpo.GetProperty("id").GetGuid().Should().NotBeEmpty();
        JsonElement confirmacao = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/{pendente}/confirmacao",
            new { etag = "etag-de-teste" }), comCalculo ? HttpStatusCode.Conflict : HttpStatusCode.OK);
        if (comCalculo) confirmacao.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.resultado_ja_publicado");
        else confirmacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    [Fact(DisplayName = "O assinado não publicado deixa de abrir quando outro arquivo do documento é publicado")]
    public async Task Abrir_AssinadoNaoPublicado_Recusa()
    {
        CenarioDoAssinadoPelaRota cenario = await CriarAsync(DateTimeOffset.UtcNow);
        Guid primeiro = await EnviarEConfirmarAsync(cenario);
        Guid publicado = await EnviarEConfirmarAsync(cenario);
        await cenario.PublicarAsync(true, publicado);
        JsonElement recusa = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{primeiro}/acesso"), HttpStatusCode.UnprocessableEntity);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.arquivo_apagado");
        (await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Get, $"{cenario.Rota}/{publicado}/acesso"), HttpStatusCode.OK))
            .GetProperty("url").GetString().Should().NotBeNullOrWhiteSpace();
    }

    private async Task<CenarioDoAssinadoPelaRota> CriarAsync(DateTimeOffset geradoEm)
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, Host);
        CenarioDoAssinadoPelaRota cenario = new(fixture, Host, rotas, _armazenamento.Verificados);
        await cenario.PrepararAsync(geradoEm);
        return cenario;
    }

    private async Task<Guid> EnviarEConfirmarAsync(CenarioDoAssinadoPelaRota cenario)
    {
        Guid id = await cenario.IniciarAsync();
        await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/{id}/confirmacao", new { etag = "etag-de-teste" }), HttpStatusCode.OK);
        await ConcluirVerificacaoAsync(cenario, id);
        return id;
    }

    private async Task ConcluirVerificacaoAsync(CenarioDoAssinadoPelaRota cenario, Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoAPublicar assinado = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<DocumentoAPublicar>().SingleAsync(item => item.Id == id);
        await _armazenamento.GravarVerificadoAsync(assinado.ChaveDefinitivaPrevista, Pdf, "application/pdf");
        await cenario.ConfirmarVerificacaoAsync(id, Pdf);
    }

    private static string EnderecoDoDocumento(CenarioDoAssinadoPelaRota cenario) => cenario.Rota[..cenario.Rota.IndexOf("/arquivos/", StringComparison.Ordinal)];
}

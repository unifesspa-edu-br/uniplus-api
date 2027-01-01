namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O recebimento do PDF assinado da lista do resultado da chamada pelas rotas, e a abertura dele com registro de acesso.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed partial class AssinadoDaListaDaChamadaEndpointTests(CascadingFixture fixture, MinioContainerFixture minio,
    ApiNoInstanteDaPublicacao api) : IClassFixture<MinioContainerFixture>,
    IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 documento fictício assinado"u8];

    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, "assinado-lista-chamada");
    private ResultadoDaChamadaNoHostDeTeste _dados = null!;
    private WebApplicationFactory<HostAssemblyMarker> _api = null!;
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        await RemoverConcessoesAsync();
        await _armazenamento.PrepararAsync();
        _dados = await ResultadoDaChamadaNoHostDeTeste.CriarComAssinantesAsync(fixture, AssinantesDoResultadoDeTeste.Lista,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        await ConcederExtrasAsync();
        _api = api.Sobre(fixture);
        _host = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAssinanteReader>(new AssinantesDoResultadoDeTeste()));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_armazenamento.Verificados));
        }));
        _publicacao = new(fixture, _dados, _host);
        await TiposDeAtoSeeder.SemearTiposAsync(fixture.Factory.Services,
            [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public async Task DisposeAsync()
    {
        await _dados.RemoverConcessoesAsync();
        await RemoverConcessoesAsync();
        await _host.DisposeAsync();
    }

    [Fact(DisplayName = "O envio do assinado da lista é iniciado, o arquivo chega ao armazenamento e a confirmação o deixa em verificação")]
    public async Task Iniciar_EnviarEConfirmar_RecebeOAssinado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 2, 2);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id,
            [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        string rota = RotaAssinado(convocados.Chamada.Id, documento, pdf);

        JsonElement inicio = await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created);
        Guid id = inicio.GetProperty("id").GetGuid();
        string url = inicio.GetProperty("urlUpload").GetString() ?? throw new InvalidOperationException("Endereço não informado.");
        string etag = await EnvioDoDocumentoAPublicar.EnviarAsync(new Uri(url), Pdf);
        JsonElement confirmacao = await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{id}/confirmacao", new { etag }), HttpStatusCode.OK);

        id.Should().NotBeEmpty();
        confirmacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    [Fact(DisplayName = "O documento de outra chamada responde 404, sem gravar o envio")]
    public async Task Iniciar_DocumentoDeOutraChamada_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste outra = await _publicacao.ConvocarAsync(2, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(primeira.Chamada.Id, [primeira.Pessoas[0].InscricaoId]);
        int anteriores = await ContarAssinadosAsync();

        JsonElement recusa = await CorpoAsync(await EnviarAsync(HttpMethod.Post, RotaAssinado(outra.Chamada.Id, documento, pdf)),
            HttpStatusCode.NotFound);

        recusa.GetProperty("code").GetString().Should().Be(ResultadoDaChamadaNoHostDeTeste.NaoEncontrado);
        (await ContarAssinadosAsync()).Should().Be(anteriores);
    }

    [Fact(DisplayName = "Sem a permissão de publicar na unidade da fase, o envio responde 404, sem gravar")]
    public async Task Iniciar_SemPermissaoNaFase_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);
        int anteriores = await ContarAssinadosAsync();

        JsonElement recusa = await CorpoAsync(await EnviarAsync(HttpMethod.Post, RotaAssinado(convocados.Chamada.Id, documento, pdf),
            conta: ResultadoDaChamadaNoHostDeTeste.PublicaSoNaDona), HttpStatusCode.NotFound);

        recusa.GetProperty("code").GetString().Should().Be(ResultadoDaChamadaNoHostDeTeste.NaoEncontrado);
        (await ContarAssinadosAsync()).Should().Be(anteriores);
    }

    [Fact(DisplayName = "A planilha da lista não recebe assinatura e responde 404 como arquivo inexistente")]
    public async Task Iniciar_Planilha_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, _, Guid planilha) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);

        JsonElement recusa = await CorpoAsync(await EnviarAsync(HttpMethod.Post, RotaAssinado(convocados.Chamada.Id, documento, planilha)),
            HttpStatusCode.NotFound);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    [Fact(DisplayName = "O documento substituído não recebe o assinado e responde 422")]
    public async Task Iniciar_DocumentoSubstituido_DocumentoDesatualizado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);
        await EncerrarPorNovaEmissaoAsync(documento);

        JsonElement recusa = await CorpoAsync(await EnviarAsync(HttpMethod.Post, RotaAssinado(convocados.Chamada.Id, documento, pdf)),
            HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.documento_desatualizado");
    }

    [Fact(DisplayName = "Com o resultado do item já publicado, o envio e a confirmação respondem 409")]
    public async Task Iniciar_ResultadoPublicado_ResultadoJaPublicado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);
        string rota = RotaAssinado(convocados.Chamada.Id, documento, pdf);
        Guid pendente = (await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        (await _publicacao.PublicarAsync(convocados.Chamada.Id)).IsSuccess.Should().BeTrue();

        JsonElement envio = await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Conflict);
        JsonElement confirmacao = await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{pendente}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.Conflict);

        envio.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.resultado_ja_publicado");
        confirmacao.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_do_resultado.resultado_ja_publicado");
    }

    [Fact(DisplayName = "Sem a permissão de publicar na unidade da fase, a confirmação responde 404 e o envio continua pendente")]
    public async Task Confirmar_SemPermissao_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(convocados.Chamada.Id, [convocados.Pessoas[0].InscricaoId]);
        string rota = RotaAssinado(convocados.Chamada.Id, documento, pdf);
        Guid assinado = await IniciarAsync(rota);

        JsonElement recusa = await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{assinado}/confirmacao",
            new { etag = "etag-de-teste" }, ResultadoDaChamadaNoHostDeTeste.PublicaSoNaDona), HttpStatusCode.NotFound);
        JsonElement confirmacao = await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{rota}/{assinado}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.OK);

        recusa.GetProperty("code").GetString().Should().Be(ResultadoDaChamadaNoHostDeTeste.NaoEncontrado);
        confirmacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    [Fact(DisplayName = "O envio de outra lista ou inexistente não é confirmado pela rota desta lista e responde 404")]
    public async Task Confirmar_EnvioDeOutroPdf_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste segunda = await _publicacao.ConvocarAsync(2, 1, 1);
        (Guid documento, Guid pdf, _) = await PrepararListaAsync(primeira.Chamada.Id, [primeira.Pessoas[0].InscricaoId]);
        (Guid outroDocumento, Guid outroPdf, _) = await PrepararListaAsync(segunda.Chamada.Id, [segunda.Pessoas[0].InscricaoId]);
        Guid assinado = await IniciarAsync(RotaAssinado(primeira.Chamada.Id, documento, pdf));
        string outraRota = RotaAssinado(segunda.Chamada.Id, outroDocumento, outroPdf);

        JsonElement deOutraLista = await CorpoAsync(await EnviarAsync(HttpMethod.Post, $"{outraRota}/{assinado}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await EnviarAsync(HttpMethod.Post,
            $"{RotaAssinado(primeira.Chamada.Id, documento, pdf)}/{Guid.CreateVersion7()}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.NotFound);

        deOutraLista.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        inexistente.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    private string RotaAssinado(Guid chamadaId, Guid documentoId, Guid arquivoId) =>
        $"{_dados.Rota(chamadaId)}/documentos-do-resultado/{documentoId}/arquivos/{arquivoId}/assinado";

    private async Task<Guid> IniciarAsync(string rota) =>
        (await CorpoAsync(await EnviarAsync(HttpMethod.Post, rota), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task<(Guid DocumentoId, Guid PdfId, Guid OdsId)> PrepararListaAsync(Guid chamadaId, Guid[] inscricoes)
    {
        Guid documento = await PedirSemGerarAsync(chamadaId);
        await ConcluirAsync(documento, inscricoes);
        (Guid pdf, Guid ods) = await ArquivosAsync(documento);
        return (documento, pdf, ods);
    }

    private Task<(Guid PdfId, Guid OdsId)> ArquivosAsync(Guid documentoId) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.Include(item => item.Arquivos).SingleAsync(item => item.Id == documentoId);
        return (documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Id,
            documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods).Id);
    });

    private Task<bool> EncerrarPorNovaEmissaoAsync(Guid id) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.SingleAsync(item => item.Id == id);
        bool encerrado = documento.EncerrarPorNovaEmissao(documento.PedidoEm.AddSeconds(2));
        await db.SaveChangesAsync();
        return encerrado;
    });

    private Task<int> ContarAssinadosAsync() => _dados.NoBancoAsync(async db =>
    {
        Guid processo = _dados.Processo.Id;
        return await db.Set<DocumentoAPublicar>().CountAsync(item => item.ProcessoSeletivoId == processo && item.ArquivoGeradoId != null);
    });

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object? corpo = null,
        string conta = ResultadoDaChamadaNoHostDeTeste.PublicaNoCga)
    {
        using HttpClient cliente = _host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.Clone();
        }
    }

    private Task<bool> ConcluirAsync(Guid id, Guid[] inscricoes) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.SingleAsync(d => d.Id == id);
        DocumentoAPublicar pdf = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Ods);
        db.AddRange(pdf, ods);
        bool concluido = documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, inscricoes),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, inscricoes)], documento.PedidoEm.AddSeconds(1));
        concluido.Should().BeTrue();
        await db.SaveChangesAsync();
        return concluido;
    });

    private async Task<Guid> PedirSemGerarAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        DefinirIdentidade(servicos, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        await using IDbContextTransaction transacao = await servicos.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        PedirListaDaChamadaCommand pedido = new(_dados.Processo.Id, _dados.Fase.Id, chamadaId, _dados.Preliminar.Id);
        (Result<Guid> resposta, _) = await PedirListaDaChamadaCommandHandler.Handle(pedido,
            servicos.GetRequiredService<ConferenciaDoPedidoDaLista>(), servicos.GetRequiredService<RegistroDoPedidoDoDocumento>(),
            servicos.GetRequiredService<IUserContext>(), servicos.GetRequiredService<TimeProvider>(),
            servicos.GetRequiredService<IUnitOfWork>(), CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await transacao.CommitAsync();
        return resposta.Value;
    }

    private static void DefinirIdentidade(IServiceProvider servicos, string conta)
    {
        DefaultHttpContext requisicao = new() { RequestServices = servicos };
        requisicao.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", conta), new Claim("iss", TestAuthHandler.DefaultIssuer), new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        servicos.GetRequiredService<IHttpContextAccessor>().HttpContext = requisicao;
    }

    private async Task RemoverConcessoesAsync()
    {
        foreach (string conta in new[] { SemPublicar, SemIdentificadores, SemSensiveis })
            await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    private async Task<HttpResponseMessage> AbrirAsync(string rota, string conta = ResultadoDaChamadaNoHostDeTeste.PublicaNoCga,
        WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient cliente = (host ?? _host).CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private RegistroDecisaoAcesso[] Registrados() =>
        [.. new[] { fixture.Factory.Services, _api.Services, _host.Services }
            .Select(static servicos => servicos.GetRequiredService<RegistroDeDecisoesDeTeste>()).Distinct()
            .SelectMany(static registro => registro.Registrados)
            .Where(registro => registro.ProcessoId == _dados.Processo.Id)];

    private RegistroDecisaoAcesso[] LeiturasDasInscricoes() =>
        [.. Registrados().Where(static registro => registro.InscricaoId is not null)];

    private string[] Negativas() =>
        [.. Registrados().Where(static registro => !registro.Permitido)
            .Select(static registro => $"{registro.AtorContaId}:{registro.Permissao}")];

    // Falha só ao registrar a leitura das inscrições: o acesso à rota também é registrado, e passa.
    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static registro => registro.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"))
                : Task.CompletedTask;
    }
}

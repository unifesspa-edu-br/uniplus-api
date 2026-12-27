namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>As recusas de acesso às rotas do documento assinado.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class AssinadoDoResultadoAcessoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string SemConcessao = "leandro.assinado.sem.concessao";
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private readonly WebApplicationFactory<HostAssemblyMarker> _host = DocumentoPelaRotaDeTeste.CriarHost(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, SemConcessao);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Theory(DisplayName = "Quem não publica documentos da fase não inicia envio nem consulta o documento")]
    [InlineData("iniciar")]
    [InlineData("consultar")]
    public async Task Rotas_SemPermissao_NaoRevelamOProcesso(string operacao)
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid arquivo = (await rotas.ObterAsync(documento)).GetProperty("arquivos")[0].GetProperty("id").GetGuid();

        JsonElement recusa = await CorpoAsync(await EnviarAsync(operacao, rotas.Rota, documento, arquivo, Guid.CreateVersion7(), SemConcessao),
            HttpStatusCode.NotFound);

        recusa.GetProperty("code").GetString().Should().Be(NaoEncontrado);
    }

    [Fact(DisplayName = "Quem não publica documentos da fase não confirma um envio pendente")]
    public async Task Confirmar_SemPermissao_RecusaEnvioPendente()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        CenarioDoAssinadoPelaRota cenario = new(fixture, _host, rotas, Substitute.For<IArmazenamentoDosArquivosVerificados>());
        await cenario.PrepararAsync(DateTimeOffset.UtcNow);
        Guid assinado = await cenario.IniciarAsync();
        JsonElement recusa = await CorpoAsync(await EnviarAsync("confirmar", rotas.Rota, cenario.DocumentoId, cenario.ArquivoId, assinado, SemConcessao),
            HttpStatusCode.NotFound);
        recusa.GetProperty("code").GetString().Should().Be(NaoEncontrado);
        JsonElement confirmacao = await CorpoAsync(await cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/{assinado}/confirmacao",
            new { etag = "etag-de-teste" }), HttpStatusCode.OK);
        confirmacao.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_VERIFICACAO");
    }

    [Theory(DisplayName = "A abertura do assinado exige publicação e as duas permissões de consulta de dados")]
    [InlineData("publicar")]
    [InlineData("identificadores")]
    [InlineData("sensiveis")]
    public async Task Abrir_SemUmaPermissao_RecusaAssinadoConfirmado(string ausente)
    {
        string conta = $"leandro.assinado.sem.{ausente}";
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
        await ConcederParaAberturaAsync(conta, ausente);
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto, DateTimeOffset.UtcNow);
        Guid arquivo = (await rotas.ObterAsync(documento)).GetProperty("arquivos")[0].GetProperty("id").GetGuid();
        (Guid assinado, string nome) = await GravarAssinadoAsync(documento, arquivo);
        await ConferirAberturaAsync(rotas.Rota, documento, arquivo, assinado);
        JsonElement recusa = await CorpoAsync(await EnviarAsync("abrir", rotas.Rota, documento, arquivo, assinado, conta), HttpStatusCode.NotFound);
        ConferirRecusaSemConteudo(recusa, NaoEncontrado, arquivo, assinado, nome);
    }

    private Task<Guid> ConcederParaAberturaAsync(string conta, string ausente)
    {
        PermissaoSelecao[] permissoes = ausente switch
        {
            "publicar" => [PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar],
            "identificadores" => [PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosSensiveisConsultar],
            "sensiveis" => [PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosIdentificadoresConsultar],
            _ => throw new ArgumentOutOfRangeException(nameof(ausente)),
        };
        return DocumentoPelaRotaDeTeste.ConcederAsync(fixture, conta, UnidadesDeTeste.Cga.OrigemId, permissoes);
    }

    [Fact(DisplayName = "A consulta de documento de outro item responde como documento inexistente")]
    public async Task Consultar_DocumentoDeOutroItem_NaoRevelaQueExiste()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        string outroItem = DocumentoPelaRotaDeTeste.RotaDoItem(rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id);

        JsonElement outro = await CorpoAsync(await ConsultarAsync(_host, $"{outroItem}/{documento}"), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await ConsultarAsync(_host, $"{outroItem}/{Guid.CreateVersion7()}"), HttpStatusCode.NotFound);

        ConferirMesmaRecusa(outro, inexistente);
    }

    [Fact(DisplayName = "A consulta de documento de outro processo responde como documento inexistente")]
    public async Task Consultar_DocumentoDeOutroProcesso_NaoRevelaQueExiste()
    {
        DocumentoPelaRotaDeTeste origem = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await origem.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        DocumentoPelaRotaDeTeste destino = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);

        JsonElement outro = await CorpoAsync(await destino.ConsultarAsync(documento), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await destino.ConsultarAsync(Guid.CreateVersion7()), HttpStatusCode.NotFound);

        ConferirMesmaRecusa(outro, inexistente);
    }

    [Fact(DisplayName = "O assinado de outro arquivo não é aberto e responde como um envio inexistente")]
    public async Task Abrir_AssinadoDeOutroArquivo_NaoRevelaQueExiste()
    {
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto, DateTimeOffset.UtcNow);
        JsonElement arquivos = (await rotas.ObterAsync(documento)).GetProperty("arquivos");
        Guid[] pdfs = [.. arquivos.EnumerateArray()
            .Where(static arquivo => arquivo.GetProperty("formato").GetProperty("codigo").GetString() == "PDF")
            .Select(static arquivo => arquivo.GetProperty("id").GetGuid())];
        Guid primeiro = pdfs[0];
        Guid segundo = pdfs[1];
        (Guid assinado, string nome) = await GravarAssinadoAsync(documento, segundo);
        await ConferirAberturaAsync(rotas.Rota, documento, segundo, assinado);
        JsonElement outro = await CorpoAsync(await EnviarAsync("abrir", rotas.Rota, documento, primeiro, assinado, Marlene), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await EnviarAsync("abrir", rotas.Rota, documento, primeiro, Guid.CreateVersion7(), Marlene), HttpStatusCode.NotFound);
        ConferirMesmaRecusa(outro, inexistente);
        ConferirRecusaSemConteudo(outro, NaoEncontrado, segundo, assinado, nome);
    }

    [Theory(DisplayName = "O assinado de outro item ou processo responde como um envio inexistente")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Abrir_AssinadoDeOutroItemOuProcesso_NaoRevelaQueExiste(bool outroProcesso)
    {
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documento = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto, DateTimeOffset.UtcNow);
        Guid arquivo = (await rotas.ObterAsync(documento)).GetProperty("arquivos")[0].GetProperty("id").GetGuid();
        (Guid assinado, string nome) = await GravarAssinadoAsync(documento, arquivo);
        await ConferirAberturaAsync(rotas.Rota, documento, arquivo, assinado);
        string rota = outroProcesso ? (await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host)).Rota
            : DocumentoPelaRotaDeTeste.RotaDoItem(rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id);
        JsonElement outro = await CorpoAsync(await EnviarAsync("abrir", rota, documento, arquivo, assinado, Marlene), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await EnviarAsync("abrir", rota, Guid.CreateVersion7(), arquivo, assinado, Marlene), HttpStatusCode.NotFound);
        ConferirMesmaRecusa(outro, inexistente);
        ConferirRecusaSemConteudo(outro, NaoEncontrado, arquivo, assinado, nome);
    }

    private async Task<(Guid Id, string Nome)> GravarAssinadoAsync(Guid documentoId, Guid arquivoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoDoResultado documento = await contexto.Set<DocumentoDoResultado>()
            .Include(item => item.Arquivos).SingleAsync(item => item.Id == documentoId);
        Guid geradoId = documento.Arquivos.Single(arquivo => arquivo.Id == arquivoId).DocumentoAPublicarId;
        DocumentoAPublicar gerado = await contexto.Set<DocumentoAPublicar>().SingleAsync(arquivo => arquivo.Id == geradoId);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, new string('a', 64), DateTimeOffset.UtcNow, assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        contexto.Set<DocumentoAPublicar>().Add(assinado);
        await contexto.SaveChangesAsync();
        return (assinado.Id, assinado.NomeArquivo);
    }

    private async Task ConferirAberturaAsync(string rota, Guid documento, Guid arquivo, Guid assinado)
    {
        using HttpResponseMessage resposta = await EnviarAsync("abrir", rota, documento, arquivo, assinado, Marlene);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
    }

    private static void ConferirRecusaSemConteudo(JsonElement resposta, string codigo, Guid arquivo, Guid assinado, string nome)
    {
        resposta.GetProperty("code").GetString().Should().Be(codigo);
        resposta.TryGetProperty("url", out _).Should().BeFalse();
        resposta.TryGetProperty("expiraEm", out _).Should().BeFalse();
        resposta.GetRawText().Should().NotContain(arquivo.ToString());
        resposta.GetRawText().Should().NotContain(assinado.ToString());
        resposta.GetRawText().Should().NotContain(nome);
        resposta.GetRawText().Should().NotContain(JsonSerializer.Serialize(nome)[1..^1]);
    }

    private static void ConferirMesmaRecusa(JsonElement resposta, JsonElement inexistente)
    {
        foreach (string campo in new[] { "code", "title", "detail" })
            resposta.GetProperty(campo).GetString().Should().Be(inexistente.GetProperty(campo).GetString(), campo);
    }

    private async Task<HttpResponseMessage> EnviarAsync(string operacao, string rota, Guid documento, Guid arquivo, Guid assinado, string conta)
    {
        using HttpClient cliente = _host.CreateClient();
        using HttpRequestMessage pedido = new(operacao is "iniciar" or "confirmar" ? HttpMethod.Post : HttpMethod.Get,
            new Uri(Endereco(operacao, rota, documento, arquivo, assinado), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (operacao == "confirmar") pedido.Content = JsonContent.Create(new { etag = "etag-de-teste" });
        return await cliente.SendAsync(pedido);
    }

    private static string Endereco(string operacao, string rota, Guid documento, Guid arquivo, Guid assinado)
    {
        string baseDoAssinado = $"{rota}/{documento}/arquivos/{arquivo}/assinado";
        return operacao switch
        {
            "iniciar" => baseDoAssinado,
            "confirmar" => $"{baseDoAssinado}/{assinado}/confirmacao",
            "abrir" => $"{baseDoAssinado}/{assinado}/acesso",
            _ => $"{rota}/{documento}",
        };
    }
}

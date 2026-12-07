namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;

[Collection(CascadingCollection.Name)]
public sealed class ModelosCongeladosNaPublicacaoTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_modelos";
    private static readonly FakeTimeProvider Relogio = new(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero));
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);
    private readonly ApoioDaExigenciaDePublicacao _exigencia = new(fixture);
    private Guid _tipoId;

    public async Task InitializeAsync()
    {
        await _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        _tipoId = await _exigencia.SemearTipoAprovadoAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task Publicar_TipoSemModelo_CongelaModeloNulo()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => _exigencia.AcrescentarExigencia(documento, true));
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await ModeloCongeladoAsync(rascunho.Id)).Should().BeNull();
    }

    [Fact]
    public async Task Publicar_ModeloAtivo_CongelaArquivosEMantemModeloDepoisDaTroca()
    {
        (Guid id, string chavePdf, string chaveDocx) = await CriarModeloAsync("Modelo inicial");
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => _exigencia.AcrescentarExigencia(documento, true));
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        ConferirModelo((await ModeloCongeladoAsync(rascunho.Id))!, id, chavePdf, chaveDocx);
        await ConferirConsultaPublicaAsync(rascunho.Id, chavePdf, chaveDocx);
        await TrocarModeloAsync(id);
        ConferirModelo((await ModeloCongeladoAsync(rascunho.Id))!, id, chavePdf, chaveDocx);
    }

    [Fact]
    public async Task Retificar_ModeloSubstituido_CongelaModeloAtualEPreservaVersaoAnterior()
    {
        (Guid anterior, string pdf, string docx) = await CriarModeloAsync("Modelo inicial");
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => _exigencia.AcrescentarExigencia(documento, true));
        using HttpResponseMessage publicacao = await _cenario.PublicarAsync(Conta, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        Guid atual = await TrocarModeloAsync(anterior);
        Guid edital = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, rascunho.Id);
        using HttpClient cliente = _cenario.HostProprio!.CreateClient();
        using HttpResponseMessage retificacao = await PublicacaoPeloEndpointDeTeste.RetificarAsync(cliente, rascunho.Id, edital);
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
        ConferirModelo((await ModeloCongeladoAsync(rascunho.Id))!, anterior, pdf, docx);
        (await ModeloCongeladoAsync(rascunho.Id, 2))!["modeloId"]!.GetValue<Guid>().Should().Be(atual);
    }

    private static void ConferirModelo(JsonNode modelo, Guid id, string pdf, string docx)
    {
        modelo["modeloId"]!.GetValue<Guid>().Should().Be(id);
        modelo["nome"]!.GetValue<string>().Should().Be("Modelo inicial");
        JsonArray arquivos = modelo["arquivos"]!.AsArray();
        arquivos.Select(a => a!["formato"]!.GetValue<string>()).Should().Equal("PDF", "DOCX");
        arquivos.Select(a => a!["tamanhoBytes"]!.GetValue<long>()).Should().Equal(42, 42);
        arquivos.Select(a => a!["chaveNoAcervo"]!.GetValue<string>()).Should().Equal(pdf, docx);
    }

    private async Task<JsonNode?> ModeloCongeladoAsync(Guid processoId, int numero = 1)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string json = await banco.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId && v.NumeroVersao == numero)
            .OrderBy(v => v.NumeroVersao).Select(v => v.ConfiguracaoCongelada).FirstAsync();
        return JsonNode.Parse(json)!["documentosExigidos"]!["exigencias"]!.AsArray()
            .Single(e => e!["chave"]!.GetValue<string>() == "comprovante")!["modelo"];
    }

    private async Task<(Guid Id, string Pdf, string Docx)> CriarModeloAsync(string nome)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new(nome, null, _tipoId)).Value!;
        ArquivoDoModeloDeDocumento docx = Confirmar(modelo, "DOCX");
        ArquivoDoModeloDeDocumento pdf = Confirmar(modelo, "PDF");
        modelo.Ativar(Relogio).IsSuccess.Should().BeTrue();
        banco.ModelosDeDocumentoDoCadastro.Add(modelo);
        await banco.SaveChangesAsync();
        ModeloDeDocumentoRepository repositorio = new(banco);
        await MarcarCopiadosAsync(repositorio, pdf, docx);
        return (modelo.Id, pdf.ChaveNoAcervoPublico, docx.ChaveNoAcervoPublico);
    }

    private static ArquivoDoModeloDeDocumento Confirmar(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", Relogio, TimeSpan.FromMinutes(10)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista).Should().BeTrue();
        return arquivo;
    }

    private async Task<Guid> TrocarModeloAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento anterior = await banco.ModelosDeDocumentoDoCadastro.SingleAsync(m => m.Id == id);
        anterior.Inativar();
        await banco.SaveChangesAsync();
        return (await CriarModeloAsync("Modelo substituto")).Id;
    }

    private async Task ConferirConsultaPublicaAsync(Guid processoId, string pdf, string docx)
    {
        using HttpClient cliente = _cenario.HostProprio!.CreateClient();
        using HttpResponseMessage resposta = await cliente.GetAsync($"/api/selecao/certames/{processoId}");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonNode corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!;
        JsonNode modelo = corpo["documentosExigidos"]!.AsArray().Select(x => x!["modelo"]).Single(x => x is not null)!;
        modelo["nome"]!.GetValue<string>().Should().Be("Modelo inicial");
        JsonArray arquivos = modelo["arquivos"]!.AsArray();
        arquivos.Select(a => a!["formato"]!["codigo"]!.GetValue<string>()).Should().Equal("PDF", "DOCX");
        arquivos.Select(a => a!["tamanhoBytes"]!.GetValue<long>()).Should().Equal(42, 42);
        string enderecoBase = _cenario.HostProprio.Services.GetRequiredService<IOptions<AcervoPublicoOptions>>().Value.EnderecoBase!.TrimEnd('/');
        arquivos.Select(a => a!["urlDownload"]!.GetValue<string>()).Should().Equal($"{enderecoBase}/{pdf}", $"{enderecoBase}/{docx}");
    }

    private static async Task MarcarCopiadosAsync(ModeloDeDocumentoRepository repositorio, ArquivoDoModeloDeDocumento pdf, ArquivoDoModeloDeDocumento docx)
    {
        await repositorio.MarcarCopiadoAoAcervoAsync(pdf.Id, Relogio.GetUtcNow(), default);
        await repositorio.MarcarCopiadoAoAcervoAsync(docx.Id, Relogio.GetUtcNow(), default);
    }
}

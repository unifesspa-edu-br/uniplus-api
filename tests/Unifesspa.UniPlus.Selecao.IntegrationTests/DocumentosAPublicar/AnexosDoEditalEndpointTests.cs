namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AnexosDoEditalEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Pessoa = "pessoa.anexos";
    private readonly ClienteDoRascunhoDeTeste _cliente = new(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Pessoa);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            PermissaoSelecao.ProcessosConfigurar.Codigo, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Definir_ItemNulo_RecusaDocumentoNaoEncontradoNaPosicao()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar documento = await SemearAsync(processo);
        string corpo = $$"""{"anexos":[{"documentoId":"{{documento.Id}}","nome":"Escolhido"},null]}""";
        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Put, RotaDosAnexos(processo), corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        conteudo.Should().Contain("anexos[1].documentoId").And.Contain("anexo_do_edital.nao_encontrado")
            .And.Contain("anexos[1].nome").And.Contain("anexo_do_edital.nome_invalido");
    }

    [Fact]
    public async Task Definir_ListaValida_RelidaPelaConsulta()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar documento = await SemearAsync(processo);
        string rota = RotaDosAnexos(processo);
        using HttpResponseMessage gravado = await _cliente.EnviarAsync(Pessoa, HttpMethod.Put, rota,
            $$"""{"anexos":[{"documentoId":"{{documento.Id}}","nome":"Escolhido"}]}""");
        using HttpResponseMessage lido = await LerAsync(rota);
        gravado.StatusCode.Should().Be(HttpStatusCode.OK);
        lido.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Corpo(gravado)).ToString().Should().Be((await Corpo(lido)).ToString());
    }

    [Fact]
    public async Task Definir_SemPermissao_Recusa()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar documento = await SemearAsync(processo, "anexo-sigiloso-definir.pdf");
        string rota = RotaDosAnexos(processo);
        using HttpResponseMessage antes = await LerAsync(rota);
        antes.StatusCode.Should().Be(HttpStatusCode.OK);
        string listaOriginal = (await Corpo(antes)).ToString();
        using HttpResponseMessage resposta = await _cliente.EnviarAsync("pessoa.sem.permissao", HttpMethod.Put, rota,
            $$"""{"anexos":[{"documentoId":"{{documento.Id}}","nome":"Nome alterado"}]}""");
        await ConferirRecusaSemRevelarAsync(resposta, documento);
        using HttpResponseMessage depois = await LerAsync(rota);
        depois.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Corpo(depois)).ToString().Should().Be(listaOriginal);
    }

    [Fact]
    public async Task Listar_SemPermissao_RecusaSemRevelarNada()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar documento = await SemearAsync(processo, "anexo-sigiloso-listar.pdf");
        using HttpResponseMessage resposta = await LerAsync(RotaDosAnexos(processo), "pessoa.sem.permissao");
        await ConferirRecusaSemRevelarAsync(resposta, documento);
    }

    private static async Task ConferirRecusaSemRevelarAsync(HttpResponseMessage resposta, DocumentoAPublicar documento)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        conteudo.Should().NotContain(documento.NomeArquivo).And.NotContain(documento.Id.ToString());
    }

    [Fact]
    public async Task Definir_DocumentoDeOutroProcesso_RecusaComoInexistente()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        Guid outroProcesso = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar outro = await SemearAsync(outroProcesso);
        using HttpResponseMessage resposta = await DefinirDocumentoAsync(processo, outro.Id);
        using HttpResponseMessage inexistente = await DefinirDocumentoAsync(processo, Guid.NewGuid());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        inexistente.StatusCode.Should().Be(resposta.StatusCode);
        (await Corpo(resposta)).GetProperty("errors").ToString().Should().Be((await Corpo(inexistente)).GetProperty("errors").ToString());
    }

    private Task<HttpResponseMessage> DefinirDocumentoAsync(Guid processo, Guid documento) =>
        _cliente.EnviarAsync(Pessoa, HttpMethod.Put, RotaDosAnexos(processo),
            $$"""{"anexos":[{"documentoId":"{{documento}}","nome":"Nome"}]}""");

    [Fact]
    public async Task Definir_RecusasDaLista_AcumulaNaSequencia()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar documento = await SemearAsync(processo);
        await SemearAsync(processo);
        string corpo = $$"""{"anexos":[{"documentoId":"{{Guid.NewGuid()}}","nome":"Outro"},{"documentoId":"{{documento.Id}}","nome":"ruim/nome"},{"documentoId":"{{documento.Id}}","nome":"Nome"}]}""";
        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Put, RotaDosAnexos(processo), corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        System.Text.Json.JsonElement corpoDaResposta = await Corpo(resposta);
        corpoDaResposta.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))
            .Should().Equal(
                ("anexos[0].documentoId", "uniplus.selecao.anexo_do_edital.nao_encontrado"),
                ("anexos[1].nome", "uniplus.selecao.anexo_do_edital.nome_invalido"),
                ("anexos[2].documentoId", "uniplus.selecao.anexo_do_edital.repetido"),
                ("anexos", "uniplus.selecao.anexo_do_edital.lista_incompleta"));
    }

    [Fact]
    public async Task Definir_NomeRepetido_RecusaSemGravar()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar primeiro = await SemearAsync(processo);
        DocumentoAPublicar segundo = await SemearAsync(processo);
        string rota = RotaDosAnexos(processo);
        using HttpResponseMessage antes = await LerAsync(rota);
        string original = (await Corpo(antes)).ToString();
        string pedido = $$"""{"anexos":[{"documentoId":"{{primeiro.Id}}","nome":"quadro"},{"documentoId":"{{segundo.Id}}","nome":"quadro.pdf"}]}""";
        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Put, rota, pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("ato_do_processo.anexo_nome_repetido");
        using HttpResponseMessage depois = await LerAsync(rota);
        (await Corpo(depois)).ToString().Should().Be(original);
    }

    [Fact]
    public async Task Remover_Anexo_SaiDaListaEDoAcessoPreservandoOrdemENomes()
    {
        Guid processo = await _cliente.CriarAsync(Pessoa, "CEPS");
        DocumentoAPublicar primeiro = await SemearAsync(processo);
        DocumentoAPublicar removido = await SemearAsync(processo);
        DocumentoAPublicar ultimo = await SemearAsync(processo);
        await DefinirTresAnexosAsync(processo, primeiro.Id, removido.Id, ultimo.Id);
        using HttpResponseMessage exclusao = await _cliente.EnviarAsync(Pessoa, HttpMethod.Delete, ApoioDaRemocaoDeDocumento.Rota(processo, removido.Id));
        using HttpResponseMessage acesso = await _cliente.EnviarAsync(Pessoa, HttpMethod.Get, $"{ApoioDaRemocaoDeDocumento.Rota(processo, removido.Id)}/acesso");
        using HttpResponseMessage lista = await LerAsync(RotaDosAnexos(processo));
        exclusao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        acesso.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Corpo(lista)).EnumerateArray().Select(a => (a.GetProperty("documentoId").GetGuid(), a.GetProperty("nome").GetString()))
            .Should().Equal((primeiro.Id, "Primeiro.pdf"), (ultimo.Id, "Último.pdf"));
    }

    private async Task DefinirTresAnexosAsync(Guid processo, Guid primeiro, Guid removido, Guid ultimo)
    {
        string corpo = $$"""{"anexos":[{"documentoId":"{{primeiro}}","nome":"Primeiro"},{"documentoId":"{{removido}}","nome":"Removido"},{"documentoId":"{{ultimo}}","nome":"Último"}]}""";
        using HttpResponseMessage resposta = await _cliente.EnviarAsync(Pessoa, HttpMethod.Put, RotaDosAnexos(processo), corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static string RotaDosAnexos(Guid processo) => $"/api/selecao/processos-seletivos/{processo}/edital/anexos";

    private async Task<DocumentoAPublicar> SemearAsync(Guid processo, string nomeArquivo = "edital.pdf")
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(processo, finalidade: FinalidadeDoDocumento.AnexoDoEdital, nomeArquivo: nomeArquivo);
        contexto.DocumentosAPublicar.Add(documento);
        await contexto.SaveChangesAsync();
        return documento;
    }

    private async Task<HttpResponseMessage> LerAsync(string rota, string pessoa = Pessoa)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Requisicao(pessoa, HttpMethod.Get, rota);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.anexo-do-edital.v1+json");
        return await cliente.SendAsync(pedido);
    }
}

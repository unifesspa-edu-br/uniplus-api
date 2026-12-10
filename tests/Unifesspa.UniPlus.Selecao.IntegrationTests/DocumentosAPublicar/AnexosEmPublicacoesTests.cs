namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AnexosEmPublicacoesTests(CascadingFixture fixture)
{
    private static readonly (string? Nome, string? Tipo, string? Hash)[] AnexosOriginais =
        [("Primeiro.pdf", "application/pdf", new string('a', 64)), ("Segundo.docx", TiposDeMidiaDeArquivo.Docx, new string('b', 64))];

    [Fact(DisplayName = "Publicação e retificações conservam os anexos de cada ato")]
    public async Task PublicarERetificar_ConsultaDePublicacoes_DevolveAnexosDeCadaAto()
    {
        const string pessoa = "pessoa.anexos.publicados";
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await cenario.ConcederConfigurarEPublicarAsync(pessoa, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(pessoa);
        DocumentoAPublicar mantido = CriarAnexo(rascunho.Id, 1, "Segundo", 'b', docx: true);
        await SemearAsync(CriarAnexo(rascunho.Id, 0, "Primeiro", 'a'), mantido);
        using HttpResponseMessage publicacao = await cenario.PublicarAsync(pessoa, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        using HttpClient cliente = cenario.HostProprio!.CreateClient();
        await ConferirAtoAsync(cliente, rascunho.Id, 1, AnexosOriginais);
        await RetificarSemListaEConferirAsync(cliente, rascunho.Id, 2, AnexosOriginais);
        await RetificarComNovaListaEConferirAsync(cliente, rascunho.Id, mantido.Id);
    }

    private async Task RetificarComNovaListaEConferirAsync(HttpClient cliente, Guid processo, Guid mantido)
    {
        DocumentoAPublicar novo = CriarAnexo(processo, 2, "Novo", 'c');
        await SemearAsync(novo);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject corpo = JsonSerializer.SerializeToNode(PublicacaoPeloEndpointDeTeste.CorpoDaRetificacao(documento))!.AsObject();
        corpo["anexos"] = JsonSerializer.SerializeToNode(new[] { new { documentoId = novo.Id, nome = "Novo" }, new { documentoId = mantido, nome = "Renomeado" } });
        using HttpResponseMessage retificacao = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
        (string? Nome, string? Tipo, string? Hash)[] esperados = [("Novo.pdf", "application/pdf", new string('c', 64)), ("Renomeado.docx", TiposDeMidiaDeArquivo.Docx, new string('b', 64))];
        await ConferirAtoAsync(cliente, processo, 3, esperados);
        await ConferirAtoAsync(cliente, processo, 1, AnexosOriginais);
        await RetificarSemListaEConferirAsync(cliente, processo, 4, esperados);
    }

    private async Task RetificarSemListaEConferirAsync(HttpClient cliente, Guid processo, int numero, (string? Nome, string? Tipo, string? Hash)[] esperados)
    {
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage retificacao = await PublicacaoPeloEndpointDeTeste.RetificarAsync(cliente, processo, documento);
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
        await ConferirAtoAsync(cliente, processo, numero, esperados);
    }

    private async Task SemearAsync(params DocumentoAPublicar[] documentos)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.DocumentosAPublicar.AddRange(documentos);
        await db.SaveChangesAsync();
    }

    private static DocumentoAPublicar CriarAnexo(Guid processo, int ordem, string nome, char hash, bool docx = false)
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(processo, finalidade: FinalidadeDoDocumento.AnexoDoEdital,
            nomeArquivo: docx ? "edital.docx" : "edital.pdf", tipoDeMidia: docx ? TiposDeMidiaDeArquivo.Docx : TiposDeMidiaDeArquivo.Pdf);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string(hash, 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        documento.DefinirApresentacaoNoEdital(ordem, nome);
        return documento;
    }

    private async Task ConferirAtoAsync(HttpClient cliente, Guid processo, int numero, (string? Nome, string? Tipo, string? Hash)[] esperados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid ato = await db.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo && v.NumeroVersao == numero).Select(v => v.AtoCriadorId).SingleAsync();
        using HttpRequestMessage pedido = new(HttpMethod.Get, $"/api/publicacoes/atos/{ato}");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.ato-normativo.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("anexos").EnumerateArray().Select(a => (a.GetProperty("nome").GetString(), a.GetProperty("tipoMidia").GetString(), a.GetProperty("hash").GetString()))
            .Should().Equal(esperados);
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// O recurso contra um documento não aceito, com o documento anexado de novo: a banca de recurso vê e abre os dois arquivos.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DocumentoAnexadoNoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A banca de recurso vê e abre o arquivo que a decisão avaliou e o que a pessoa anexou no recurso")]
    public async Task Recurso_ComODocumentoAnexadoDeNovo_ABancaAbreOsDoisArquivos()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        Guid anexado = await cenario.RecorrerComOLaudoAnexadoAsync();

        JsonElement conteudo = await cenario.ConsultarComoBancaAsync("conteudo");

        ConferirOsArquivosDoConteudo(conteudo, cenario.ArquivoAvaliado, anexado);
        await AbrirAsync(cenario, cenario.ArquivoAvaliado);
        await AbrirAsync(cenario, anexado);
    }

    private static void ConferirOsArquivosDoConteudo(JsonElement conteudo, Guid avaliado, Guid anexado)
    {
        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        ArquivoDoUnicoItem(recurso.GetProperty("documentos")).Should().Be(anexado);
        JsonElement contestado = conteudo.GetProperty("resultadoContestado").GetProperty("documentos")
            .EnumerateArray().Should().ContainSingle().Subject;
        ArquivoDoUnicoItem(contestado.GetProperty("arquivos")).Should().Be(avaliado);
    }

    private static Guid ArquivoDoUnicoItem(JsonElement lista) =>
        lista.EnumerateArray().Should().ContainSingle().Subject.GetProperty("arquivoId").GetGuid();

    private static async Task AbrirAsync(ResultadoIndeferidoNaAnaliseDeTeste cenario, Guid arquivo)
    {
        JsonElement acesso = await cenario.ConsultarComoBancaAsync($"arquivos/{arquivo}/acesso");
        new Uri(acesso.GetProperty("url").GetString()!).AbsolutePath.Should().EndWith(ArquivoDaApresentacao.ChaveDefinitivaDe(arquivo));
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// O recurso contra um documento não aceito, com o documento anexado de novo: a banca de recurso vê e abre os dois arquivos.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DocumentoAnexadoNoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A pessoa designada abre o documento anexado no recurso e o acesso à inscrição é registrado")]
    public async Task Arquivo_AnexadoNoRecurso_AbreERegistraAInscricao()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        Guid arquivo = await cenario.RecorrerComOLaudoAnexadoAsync();
        JsonElement conteudo = await cenario.ConsultarComoBancaAsync("conteudo");
        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        ArquivoDoUnicoItem(recurso.GetProperty("documentos")).Should().Be(arquivo);
        RegistroDeDecisoesDeTeste registro = fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>();
        int anteriores = registro.Registrados.Count;

        await AbrirAsync(cenario, arquivo);

        IEnumerable<RegistroDecisaoAcesso> registros = registro.Registrados.Skip(anteriores);
        ConferirRegistros(registros, cenario, arquivo);
    }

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

    [Fact(DisplayName = "Dois documentos recusados pela mesma banca aparecem em um só julgamento")]
    public async Task Recurso_ComDoisDocumentosDaMesmaBanca_GeraUmJulgamentoComOsDois()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        Guid[] anexados = await cenario.RecorrerComDoisDocumentosAsync();

        JsonElement conteudo = await cenario.ConsultarComoBancaAsync("conteudo");

        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        recurso.GetProperty("documentos").EnumerateArray().Select(item => item.GetProperty("arquivoId").GetGuid())
            .Should().BeEquivalentTo(anexados);
        conteudo.GetProperty("resultadoContestado").GetProperty("documentos").EnumerateArray()
            .SelectMany(item => item.GetProperty("arquivos").EnumerateArray()).Select(item => item.GetProperty("arquivoId").GetGuid())
            .Should().BeEquivalentTo([cenario.ArquivoAvaliado, cenario.OutroArquivoAvaliado]);
    }

    private static void ConferirRegistros(IEnumerable<RegistroDecisaoAcesso> registros, ResultadoIndeferidoNaAnaliseDeTeste cenario, Guid arquivo)
    {
        registros.Should().Contain(item => item.AtorContaId == cenario.ContaDaBanca && item.InscricaoId == cenario.InscricaoId);
        registros.Should().Contain(item => item.AtorContaId == cenario.ContaDaBanca && item.ResourceId == arquivo
            && item.ResourceTipo == ResourceTiposSelecao.DocumentoDaInscricao && item.ProcessoId == cenario.ProcessoId && item.Permitido);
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

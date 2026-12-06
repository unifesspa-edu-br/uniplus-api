namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ApresentacaoDoModeloNoAcervoTests(ConfiguracaoDbFixture banco, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private readonly AcervoDosModelosDeTeste _acervo = new(banco, minio);
    public Task InitializeAsync() => _acervo.ProvisionarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("PDF", "pdf", "application/pdf")]
    [InlineData("DOCX", "docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("XLSX", "xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("ODT", "odt", "application/vnd.oasis.opendocument.text")]
    [InlineData("ODS", "ods", "application/vnd.oasis.opendocument.spreadsheet")]
    public async Task Copia_NosCincoFormatos_EBaixadaComMetadados(string formato, string extensao, string tipo)
    {
        await using UniPlusDbContext db = _acervo.Contexto();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        ArquivoDoModeloDeDocumento arquivo = await _acervo.ConfirmarAsync(modelo, formato);
        modelo.Ativar(AcervoDosModelosDeTeste.Relogio).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
        await _acervo.CopiarAsync(db, modelo.Id, arquivo.Id);
        using HttpResponseMessage resposta = await AcervoDosModelosDeTeste.LerAsync(_acervo.Endereco(arquivo));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resposta.Content.ReadAsByteArrayAsync()).Should().Equal(AcervoDosModelosDeTeste.Conteudo);
        ConferirCabecalhos(resposta, extensao, tipo);
        ConferirProcedencia(resposta, modelo, arquivo);
    }

    private static void ConferirProcedencia(HttpResponseMessage resposta, ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo)
    {
        resposta.Headers.NonValidated["x-amz-meta-modelo-de-documento-id"].ToString().Should().Be(modelo.Id.ToString("D"));
        resposta.Headers.NonValidated["x-amz-meta-arquivo-do-modelo-id"].ToString().Should().Be(arquivo.Id.ToString("D"));
        resposta.Headers.NonValidated["x-amz-meta-sha256"].ToString().Should().Be(arquivo.HashSha256);
    }

    private static void ConferirCabecalhos(HttpResponseMessage resposta, string extensao, string tipo)
    {
        resposta.Content.Headers.NonValidated["Content-Type"].ToString().Should().Be(tipo);
        resposta.Headers.NonValidated["Cache-Control"].ToString().Should().Be("public, max-age=31536000, immutable");
        resposta.Content.Headers.NonValidated["Content-Disposition"].ToString().Should().Be(
            $"attachment; filename=\"Declaracao modelo.{extensao}\"; filename*=UTF-8''Declara%C3%A7%C3%A3o%20modelo.{extensao}");
    }
}

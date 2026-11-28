namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosDaInscricao;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O pedido de envio de documento da inscrição pelo HTTP: a exigência e o tamanho do arquivo ausentes ou nulos são
/// recusados com 422 como campos obrigatórios, juntos, antes de qualquer alteração da inscrição; o tamanho zero
/// informado e a exigência informada que não existe continuam recusados pelo motivo próprio.
/// </summary>
[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class CamposObrigatoriosDoEnvioDeDocumentoEndpointTests
{
    private const string Dono = "sub-campos-obrigatorios-do-envio";

    private readonly InstantesEmResiduoFixture _fixture;

    public CamposObrigatoriosDoEnvioDeDocumentoEndpointTests(InstantesEmResiduoFixture fixture) => _fixture = fixture;

    private InstantesEmResiduoApiFactory Fabrica => _fixture.Factory;

    [Theory(DisplayName = "Corpo sem a exigência e sem o tamanho, ou com os dois nulos, é recusado com 422 nos dois campos e a inscrição não muda")]
    [InlineData("""{ "tipoDeMidia": "application/pdf" }""")]
    [InlineData("""{ "exigenciaId": null, "tamanhoBytes": null, "tipoDeMidia": "application/pdf" }""")]
    public async Task SemExigenciaESemTamanho_422_ComOsDoisCamposEInscricaoIntacta(string corpo)
    {
        (Guid processoId, _) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);
        int arquivosAntes = await ContarArquivosAsync();

        using HttpResponseMessage resposta = await IniciarEnvioAsync(processoId, corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(resposta, "exigenciaId", "tamanhoBytes");
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
        (await ContarArquivosAsync()).Should().Be(arquivosAntes);
    }

    [Fact(DisplayName = "Corpo sem o tamanho, com a exigência existente, é recusado com 422 só no tamanho e a inscrição não muda")]
    public async Task SemTamanho_422_ApenasOTamanho()
    {
        (Guid processoId, Guid exigenciaId) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await IniciarEnvioAsync(processoId, JsonSerializer.Serialize(new { exigenciaId, tipoDeMidia = "application/pdf" }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoBytes");
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Fact(DisplayName = "Corpo sem o tamanho e com tipo de mídia que nenhuma exigência aceita é recusado com 422 nos dois campos e a inscrição não muda")]
    public async Task SemTamanhoEComFormatoRecusado_422_ComOsDoisCamposEInscricaoIntacta()
    {
        (Guid processoId, Guid exigenciaId) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await IniciarEnvioAsync(processoId, JsonSerializer.Serialize(new { exigenciaId, tipoDeMidia = "text/plain" }));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("tamanhoBytes").And.Contain("tipoDeMidia").And.Contain(RecusaDeCampoObrigatorioNoDominio.Code);
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Fact(DisplayName = "Corpo sem a exigência e com tamanho zero é recusado com 422 na exigência e no arquivo vazio, e a inscrição não muda")]
    public async Task SemExigenciaEComTamanhoZero_422_ComOsDoisCamposEInscricaoIntacta()
    {
        (Guid processoId, _) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await IniciarEnvioAsync(processoId, """{ "tipoDeMidia": "application/pdf", "tamanhoBytes": 0 }""");

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("exigenciaId", RecusaDeCampoObrigatorioNoDominio.Code), ("tamanhoBytes", "uniplus.selecao.documento_da_inscricao.arquivo_vazio"));
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Fact(DisplayName = "Corpo sem a exigência e com tipo de mídia que a API nunca aceita é recusado com 422 nos dois campos, e a inscrição não muda")]
    public async Task SemExigenciaEComMidiaInaceitavel_422_ComOsDoisCamposEInscricaoIntacta()
    {
        (Guid processoId, _) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await IniciarEnvioAsync(processoId, """{ "tipoDeMidia": "text/plain", "tamanhoBytes": 1024 }""");

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("exigenciaId", RecusaDeCampoObrigatorioNoDominio.Code), ("tipoDeMidia", "uniplus.selecao.documento_da_inscricao.formato_nao_aceito_pela_exigencia"));
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Fact(DisplayName = "Exigência informada que não existe com o tamanho ausente é recusada com 422 nos dois campos, e a inscrição não muda")]
    public async Task ExigenciaInexistenteSemTamanho_422_ComOsDoisCamposEInscricaoIntacta()
    {
        (Guid processoId, _) = await PrepararInscricaoAsync();
        string etagAntes = await LerEtagDaInscricaoAsync(processoId);

        using HttpResponseMessage resposta = await IniciarEnvioAsync(
            processoId, JsonSerializer.Serialize(new { exigenciaId = Guid.CreateVersion7(), tipoDeMidia = "application/pdf" }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("tamanhoBytes", RecusaDeCampoObrigatorioNoDominio.Code), ("exigenciaId", "uniplus.selecao.documento_da_inscricao.exigencia_nao_encontrada"));
        (await LerEtagDaInscricaoAsync(processoId)).Should().Be(etagAntes);
    }

    [Fact(DisplayName = "Tamanho zero informado continua recusado como arquivo vazio, no campo do tamanho")]
    public async Task TamanhoZeroInformado_422_ArquivoVazio()
    {
        (Guid processoId, Guid exigenciaId) = await PrepararInscricaoAsync();

        using HttpResponseMessage resposta = await IniciarEnvioAsync(
            processoId, JsonSerializer.Serialize(new { exigenciaId, tipoDeMidia = "application/pdf", tamanhoBytes = 0 }));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("tamanhoBytes", "uniplus.selecao.documento_da_inscricao.arquivo_vazio"));
    }

    [Fact(DisplayName = "Exigência informada que não existe continua recusada como não encontrada, com 404")]
    public async Task ExigenciaInexistenteInformada_404()
    {
        (Guid processoId, _) = await PrepararInscricaoAsync();

        using HttpResponseMessage resposta = await IniciarEnvioAsync(
            processoId, JsonSerializer.Serialize(new { exigenciaId = Guid.CreateVersion7(), tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<(Guid ProcessoId, Guid ExigenciaId)> PrepararInscricaoAsync()
    {
        (Guid processoId, Guid exigenciaId) = await ProcessoPublicadoComExigenciaDeDocumento.PublicarAsync(Fabrica);
        using HttpResponseMessage rascunho = await EnviarComoCandidatoAsync(
            HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null);
        rascunho.StatusCode.Should().Be(HttpStatusCode.OK, await rascunho.Content.ReadAsStringAsync());
        return (processoId, exigenciaId);
    }

    private Task<HttpResponseMessage> IniciarEnvioAsync(Guid processoId, string corpoJson) =>
        EnviarComoCandidatoAsync(HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/inscricao/documentos/envios", null, corpoJson);

    private async Task<string> LerEtagDaInscricaoAsync(Guid processoId)
    {
        using HttpResponseMessage resposta = await EnviarComoCandidatoAsync(
            HttpMethod.Get, $"/api/selecao/processos-seletivos/{processoId}/inscricao", "inscricao", null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return resposta.Headers.ETag!.Tag;
    }

    private async Task<int> ContarArquivosAsync()
    {
        await using AsyncServiceScope escopo = Fabrica.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ArquivosDaApresentacao.AsNoTracking().CountAsync();
    }

    private async Task<HttpResponseMessage> EnviarComoCandidatoAsync(HttpMethod metodo, string rota, string? recurso, string? corpoJson)
    {
        using HttpClient client = Fabrica.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Dono);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", recurso is null ? "application/json" : $"application/vnd.uniplus.{recurso}.v1+json");
        if (corpoJson is not null)
        {
            pedido.Content = new StringContent(corpoJson, System.Text.Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(pedido);
    }
}

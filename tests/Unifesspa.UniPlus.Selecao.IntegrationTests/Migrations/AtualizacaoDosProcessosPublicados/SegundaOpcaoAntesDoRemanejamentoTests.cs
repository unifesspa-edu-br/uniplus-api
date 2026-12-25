namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>O processo publicado antes de existir o preenchimento das vagas passa a oferecer a vaga à 2ª opção antes de remanejá-la.</summary>
[Collection("Atualizacao dos processos publicados")]
public sealed class SegundaOpcaoAntesDoRemanejamentoTests : IAsyncLifetime, IDisposable
{
    private const string DepoisDaSegundaOpcao = "REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO";
    private readonly ApoioDaAtualizacaoDosProcessos _apoio = new();

    public Task InitializeAsync() => _apoio.InitializeAsync();
    public Task DisposeAsync() => _apoio.DisposeAsync();
    public void Dispose() => _apoio.Dispose();

    [Theory(DisplayName = "A versão publicada com a ordem antiga aceita a retificação para as duas regras novas e continua como foi publicada")]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Retificar_VersaoComOrdemAntiga_PublicaAsDuasRegrasEConservaAAnterior(int posicao)
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await _apoio.PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        Guid processo = Guid.Parse(processos[posicao]);
        (JsonObject anterior, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Regras(anterior).Should().Be(("v1", null));
        string[] gravada = await ConferenciaDasVersoesPublicadas.LerVersaoAnteriorAsync(_apoio, processo);

        JsonObject enviada = await RetificarAsync(cliente, host.Servicos, processo);

        Regras((await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo)).Documento).Should().Be(("v2", DepoisDaSegundaOpcao));
        await ConferenciaDasVersoesPublicadas.ConferirAsync(_apoio, cliente, processo, enviada, anterior, etag, gravada);
        ConferirResumo(gravada.Should().ContainSingle().Subject);
    }

    private static async Task<JsonObject> RetificarAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        JsonObject corpo = await RetificacaoAposAtualizacao.PrepararSemCicloAsync(cliente, servicos, processo);
        JsonObject enviada = corpo["configuracao"]!.AsObject();
        RetificacaoAposAtualizacao.RetirarFaseDeHomologacao(enviada);
        DeclararASegundaOpcaoAntes(enviada);
        RetirarCamposSoDeLeitura(enviada);
        await EnviarAsync(cliente, processo, corpo);
        return enviada;
    }

    private static void DeclararASegundaOpcaoAntes(JsonObject configuracao)
    {
        configuracao["classificacao"]!["regraOrdemAlocacao"]!["versao"] = "v2";
        configuracao["preenchimentoDasVagas"]!["regraDoMomentoDoRemanejamento"]!["codigo"] = DepoisDaSegundaOpcao;
    }

    /// <summary>A versão exportada traz campos calculados na publicação, que a importação ignora e a versão nova calcula de novo.</summary>
    private static void RetirarCamposSoDeLeitura(JsonObject configuracao) =>
        new NormalizacaoDoDocumento(new EsquemaDoDocumentoDaConfiguracao().Forma).Normalizar(configuracao).Should().BeEmpty();

    private static async Task EnviarAsync(HttpClient cliente, Guid processo, JsonObject corpo)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static (string? Alocacao, string? Momento) Regras(JsonObject configuracao) =>
        (configuracao["classificacao"]!["regraOrdemAlocacao"]!["versao"]!.GetValue<string>(),
            configuracao["preenchimentoDasVagas"]?["regraDoMomentoDoRemanejamento"]?["codigo"]?.GetValue<string>());

    private static void ConferirResumo(string bytesEResumo)
    {
        string[] partes = bytesEResumo.Split(':');
        Convert.ToHexStringLower(SHA256.HashData(Convert.FromHexString(partes[0]))).Should().Be(partes[1].Trim());
    }
}

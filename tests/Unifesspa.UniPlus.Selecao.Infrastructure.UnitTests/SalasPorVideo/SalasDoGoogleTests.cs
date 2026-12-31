namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using System.Net;
using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

public sealed class SalasDoGoogleTests
{
    private const string Nome = "spaces/sala123";
    private const string Link = "https://meet.google.com/abc-defg-hij";
    private const string Resposta = """{"name":"spaces/sala123","config":{"accessType":"RESTRICTED","artifactConfig":{"recordingConfig":{"autoRecordingGeneration":"ON"}}}}""";

    [Fact]
    public async Task Localizar_ComLink_ConsultaCodigoDaReuniao()
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Resposta));
        RespostaDaSala resposta = await ambiente.Salas.LocalizarAsync(Link, default);
        Assert.Equal(DesfechoDaSala.Concluida, resposta.Desfecho);
        Assert.Equal(HttpMethod.Get, Assert.Single(ambiente.Manipulador.Metodos));
        Assert.Equal("/v2/spaces/abc-defg-hij", Assert.Single(ambiente.Manipulador.Enderecos));
        Assert.Equal("https://www.googleapis.com/auth/meetings.space.settings", Assert.Single(Assert.Single(ambiente.Acesso.Escopos)));
        Assert.Equal("", Assert.Single(ambiente.Manipulador.Corpos));
    }

    [Fact]
    public async Task Consultar_ComNome_ConsultaSala()
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Resposta));
        RespostaDaSala resposta = await ambiente.Salas.ConsultarAsync(Nome, default);
        Assert.Equal(Nome, resposta.Sala!.Nome);
        Assert.True(resposta.Sala.Restrita);
        Assert.True(resposta.Sala.GravacaoLigada);
        Assert.Equal(HttpMethod.Get, Assert.Single(ambiente.Manipulador.Metodos));
        Assert.Equal("/v2/" + Nome, Assert.Single(ambiente.Manipulador.Enderecos));
        Assert.Equal("", Assert.Single(ambiente.Manipulador.Corpos));
        ConferirEscopo(ambiente);
    }

    [Fact]
    public async Task Restringir_ComNome_EnviaSomenteRestricao()
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Resposta));
        await ambiente.Salas.RestringirAsync(Nome, default);
        Assert.Equal(HttpMethod.Patch, Assert.Single(ambiente.Manipulador.Metodos));
        Assert.Equal("/v2/" + Nome + "?updateMask=config.accessType", Assert.Single(ambiente.Manipulador.Enderecos));
        JsonNode corpo = JsonNode.Parse(Assert.Single(ambiente.Manipulador.Corpos))!;
        Assert.Equal("RESTRICTED", (string?)corpo["config"]?["accessType"]);
        Assert.Null(corpo["config"]?["artifactConfig"]);
        ConferirEscopo(ambiente);
    }

    [Theory]
    [InlineData(true, "ON")]
    [InlineData(false, "OFF")]
    public async Task DefinirGravacao_ComNome_EnviaSomenteGravacao(bool ligada, string valor)
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Resposta));
        await ambiente.Salas.DefinirGravacaoAsync(Nome, ligada, default);
        Assert.Equal(HttpMethod.Patch, Assert.Single(ambiente.Manipulador.Metodos));
        Assert.Equal("/v2/" + Nome + "?updateMask=config.artifactConfig.recordingConfig.autoRecordingGeneration", Assert.Single(ambiente.Manipulador.Enderecos));
        JsonNode corpo = JsonNode.Parse(Assert.Single(ambiente.Manipulador.Corpos))!;
        Assert.Equal(valor, (string?)corpo["config"]?["artifactConfig"]?["recordingConfig"]?["autoRecordingGeneration"]);
        Assert.Null(corpo["config"]?["accessType"]);
        ConferirEscopo(ambiente);
    }

    [Theory]
    [InlineData("ON", true)]
    [InlineData("OFF", false)]
    [InlineData(null, null)]
    public async Task Consultar_ComGravacao_DevolveValorInformado(string? valor, bool? esperado)
    {
        using var ambiente = new Ambiente();
        string json = valor is null ? """{"name":"spaces/sala123"}""" : Resposta.Replace("ON", valor, StringComparison.Ordinal);
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, json));
        Assert.Equal(esperado, (await ambiente.Salas.ConsultarAsync(Nome, default)).Sala!.GravacaoLigada);
    }

    [Theory]
    [InlineData(404, DesfechoDaSala.Ausente)]
    [InlineData(410, DesfechoDaSala.Ausente)]
    [InlineData(408, DesfechoDaSala.FalhaTemporaria)]
    [InlineData(429, DesfechoDaSala.FalhaTemporaria)]
    [InlineData(500, DesfechoDaSala.FalhaTemporaria)]
    [InlineData(400, DesfechoDaSala.FalhaDefinitiva)]
    [InlineData(401, DesfechoDaSala.FalhaDefinitiva)]
    [InlineData(403, DesfechoDaSala.FalhaDefinitiva)]
    public async Task Consultar_ComErroHttp_ClassificaResposta(int codigo, DesfechoDaSala esperado)
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue(((HttpStatusCode)codigo, "{}"));
        Assert.Equal(esperado, (await ambiente.Salas.ConsultarAsync(Nome, default)).Desfecho);
    }

    [Theory]
    [InlineData("""{"error":{"status":"RESOURCE_EXHAUSTED"}}""")]
    [InlineData("""{"error":{"details":[{"reason":"RATE_LIMIT_EXCEEDED"}]}}""")]
    [InlineData("""{"error":{"errors":[{"reason":"rateLimitExceeded"}]}}""")]
    public async Task Consultar_ComLimiteDeUso_DevolveFalhaTemporaria(string json)
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.Forbidden, json));
        Assert.Equal(DesfechoDaSala.FalhaTemporaria, (await ambiente.Salas.ConsultarAsync(Nome, default)).Desfecho);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    public async Task Consultar_ComRespostaInvalida_DevolveFalhaTemporaria(string json)
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, json));
        Assert.Equal(DesfechoDaSala.FalhaTemporaria, (await ambiente.Salas.ConsultarAsync(Nome, default)).Desfecho);
    }

    [Theory]
    [InlineData("http://meet.google.com/abc-defg-hij")]
    [InlineData("https://outro.exemplo/abc-defg-hij")]
    [InlineData("https://meet.google.com/")]
    [InlineData("https://meet.google.com/abc-defg-hij/outro")]
    public async Task Localizar_ComLinkInvalido_NaoChamaRede(string link)
    {
        using var ambiente = new Ambiente();
        Assert.Equal(DesfechoDaSala.FalhaDefinitiva, (await ambiente.Salas.LocalizarAsync(link, default)).Desfecho);
        Assert.Empty(ambiente.Manipulador.Metodos);
        Assert.Empty(ambiente.Acesso.Escopos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sala123")]
    [InlineData("spaces/")]
    [InlineData("spaces/um/outro")]
    public async Task Operacoes_ComNomeInvalido_NaoChamamRede(string nome)
    {
        using var ambiente = new Ambiente();
        Assert.Equal(DesfechoDaSala.FalhaDefinitiva, (await ambiente.Salas.ConsultarAsync(nome, default)).Desfecho);
        Assert.Equal(DesfechoDaSala.FalhaDefinitiva, (await ambiente.Salas.RestringirAsync(nome, default)).Desfecho);
        Assert.Equal(DesfechoDaSala.FalhaDefinitiva, (await ambiente.Salas.DefinirGravacaoAsync(nome, true, default)).Desfecho);
        Assert.Empty(ambiente.Manipulador.Metodos);
    }

    [Theory]
    [InlineData(AcessoAoGoogleErrorCodes.Desligado, DesfechoDaSala.IntegracaoDesligada)]
    [InlineData(AcessoAoGoogleErrorCodes.NaoObtido, DesfechoDaSala.FalhaTemporaria)]
    [InlineData(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta, DesfechoDaSala.FalhaDefinitiva)]
    [InlineData(AcessoAoGoogleErrorCodes.Recusado, DesfechoDaSala.FalhaDefinitiva)]
    public async Task Consultar_SemAcesso_NaoChamaRede(string codigo, DesfechoDaSala esperado)
    {
        using var ambiente = new Ambiente();
        ambiente.Acesso.Resposta = Result<string>.Failure(new(codigo, "erro"));
        Assert.Equal(esperado, (await ambiente.Salas.ConsultarAsync(Nome, default)).Desfecho);
        Assert.Empty(ambiente.Manipulador.Metodos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_ComFalhaDeRedeOuTempoEsgotado_DevolveFalhaTemporaria(bool rede)
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Falha = rede ? new HttpRequestException(Link) : new OperationCanceledException();
        Assert.Equal(DesfechoDaSala.FalhaTemporaria, (await ambiente.Salas.ConsultarAsync(Nome, default)).Desfecho);
    }

    [Fact]
    public async Task Consultar_ComCancelamentoDoChamador_PropagaCancelamento()
    {
        using var ambiente = new Ambiente();
        using var cancelamento = new CancellationTokenSource();
        cancelamento.Cancel();
        ambiente.Manipulador.Falha = new OperationCanceledException();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ambiente.Salas.ConsultarAsync(Nome, cancelamento.Token));
    }

    [Fact]
    public async Task Consultar_ComRespostaOuFalha_NaoExpoeNomeNemLink()
    {
        using var ambiente = new Ambiente();
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Resposta));
        RespostaDaSala resposta = await ambiente.Salas.ConsultarAsync(Nome, default);
        ambiente.Manipulador.Falha = new HttpRequestException(Link + Nome);
        await ambiente.Salas.ConsultarAsync(Nome, default);
        Assert.Equal("SalaDoGoogle", resposta.Sala!.ToString());
        Assert.DoesNotContain(Nome, resposta.ToString(), StringComparison.Ordinal);
        Assert.All(ambiente.Registros.Mensagens, texto => { Assert.DoesNotContain(Nome, texto, StringComparison.Ordinal); Assert.DoesNotContain(Link, texto, StringComparison.Ordinal); });
        Assert.Equal(2, ambiente.Registros.Mensagens.Count);
    }

    private static void ConferirEscopo(Ambiente ambiente) =>
        Assert.Equal("https://www.googleapis.com/auth/meetings.space.settings", Assert.Single(Assert.Single(ambiente.Acesso.Escopos)));

    private sealed class Ambiente : IDisposable
    {
        public Ambiente()
        {
            IHttpClientFactory fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new AutorizacaoNoEnvio(Manipulador), false) { BaseAddress = new Uri("https://meet.googleapis.com/v2/") });
            Salas = new SalasDoGoogle(fabrica, Acesso, Registros);
        }
        public AcessoFalso Acesso { get; } = new();
        public Manipulador Manipulador { get; } = new();
        public Registro<SalasDoGoogle> Registros { get; } = new();
        public SalasDoGoogle Salas { get; }
        public void Dispose() => Manipulador.Dispose();
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class PrazoDaCorrecaoNaInscricaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Obter_EnviadaSemArquivoAlterado_MostraPrazoAberto()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage resposta = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument inscricao = await LerAsync(resposta);
        inscricao.RootElement.GetProperty("prazoDaCorrecao").GetProperty("aberto").GetBoolean().Should().BeTrue();
        inscricao.RootElement.GetProperty("alteracaoNaoEnviada").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Obter_EnviadaDepoisDoFim_MostraPrazoFechado()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage antes = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument inscricao = await LerAsync(antes);
        DateTimeOffset fim = inscricao.RootElement.GetProperty("prazoDaCorrecao").GetProperty("fim").GetDateTimeOffset();
        fixture.Factory.Relogio.ParaNo(fim.AddSeconds(1));
        using HttpResponseMessage depois = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument fechada = await LerAsync(depois);
        fechada.RootElement.GetProperty("prazoDaCorrecao").GetProperty("aberto").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Iniciar_InscricaoEnviada_MostraPrazo()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage resposta = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, null, true);
        using JsonDocument inscricao = await LerAsync(resposta);
        inscricao.RootElement.GetProperty("prazoDaCorrecao").GetProperty("aberto").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task ObterESalvar_Rascunho_NaoMostraPrazo()
    {
        DateTimeOffset fim = new(2027, 3, 31, 12, 0, 0, TimeSpan.Zero);
        (Guid processo, _, _) = await _apoio.Processo.PrepararAsync(fim);
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument rascunho = await LerAsync(leitura);
        rascunho.RootElement.GetProperty("prazoDaCorrecao").ValueKind.Should().Be(JsonValueKind.Null);
        object pedido = new { respostas = new { }, grupos = new { }, aceites = Array.Empty<object>() };
        using HttpResponseMessage salvo = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Put, processo, pedido, true, leitura.Headers.ETag!.Tag);
        using JsonDocument resposta = await LerAsync(salvo);
        resposta.RootElement.GetProperty("prazoDaCorrecao").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task<JsonDocument> LerAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonDocument.Parse(corpo);
    }
}

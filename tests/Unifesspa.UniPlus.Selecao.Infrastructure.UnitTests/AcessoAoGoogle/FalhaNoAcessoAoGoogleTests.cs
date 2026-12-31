namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

public sealed class FalhaNoAcessoAoGoogleTests
{
    private const string Segredo = "segredo-devolvido-pelo-google";

    [Theory]
    [InlineData(GoogleFalso.TrocaDoTokenDoPod, 1, "TrocaDoTokenDoPod")]
    [InlineData(GoogleFalso.Assinatura, 2, "AssinaturaPelaContaDeServico")]
    [InlineData(GoogleFalso.TrocaDaAssinatura, 3, "TrocaDaAssinaturaPeloTokenDeAcesso")]
    public async Task RecusaDoGoogle_ViraErroSemLevarSegredoEParaNoPasso(string endereco, int chamadas, string passo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        ConcurrentQueue<Activity> atividades = [];
        using ActivityListener ouvinte = Ouvir(atividades);
        using Activity atividade = IniciarAtividade();
        cenario.Google.Responder(endereco, HttpStatusCode.Forbidden, $$"""{"error":"{{Segredo}} {{GoogleFalso.TokenDeAcesso}}"}""");

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.Recusado);
        cenario.Google.Chamadas.Should().HaveCount(chamadas);
        cenario.Registros.Texto.Should().Contain($"Passo={passo} Causa=403");
        ConferirSigilo(cenario, resultado);
        ConferirAtividadesECabecalhos(cenario, atividades, atividade);
    }

    [Theory]
    [InlineData(400, AcessoAoGoogleErrorCodes.Recusado)]
    [InlineData(401, AcessoAoGoogleErrorCodes.Recusado)]
    [InlineData(408, AcessoAoGoogleErrorCodes.NaoObtido)]
    [InlineData(429, AcessoAoGoogleErrorCodes.NaoObtido)]
    [InlineData(500, AcessoAoGoogleErrorCodes.NaoObtido)]
    [InlineData(503, AcessoAoGoogleErrorCodes.NaoObtido)]
    public async Task StatusSemSucesso_PreservaACategoriaDaFalha(int status, string codigo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, (HttpStatusCode)status, Segredo);

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(codigo);
        ConferirSigilo(cenario, resultado);
    }

    [Theory]
    [InlineData(GoogleFalso.TrocaDoTokenDoPod, false)]
    [InlineData(GoogleFalso.TrocaDoTokenDoPod, true)]
    [InlineData(GoogleFalso.Assinatura, false)]
    [InlineData(GoogleFalso.Assinatura, true)]
    [InlineData(GoogleFalso.TrocaDaAssinatura, false)]
    [InlineData(GoogleFalso.TrocaDaAssinatura, true)]
    public async Task FalhaDeRedeOuTempoEsgotado_ViraErroSemAMensagemDaExcecao(string endereco, bool esgotouTempo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        ConcurrentQueue<Activity> atividades = [];
        using ActivityListener ouvinte = Ouvir(atividades);
        using Activity atividade = IniciarAtividade();
        cenario.Google.Responder(endereco, () => Task.FromException<HttpResponseMessage>(FalhaDaChamada(cenario, esgotouTempo)));

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.NaoObtido);
        ConferirSigilo(cenario, resultado);
        ConferirAtividadesECabecalhos(cenario, atividades, atividade);
    }

    [Theory]
    [InlineData(GoogleFalso.TrocaDoTokenDoPod, "segredo-devolvido-pelo-google")]
    [InlineData(GoogleFalso.Assinatura, """{"keyId":"segredo-devolvido-pelo-google"}""")]
    [InlineData(GoogleFalso.TrocaDaAssinatura, """{"access_token":"segredo-devolvido-pelo-google"}""")]
    [InlineData(GoogleFalso.TrocaDaAssinatura, "null")]
    public async Task RespostaForaDoEsperado_ViraErroSemLevarOCorpo(string endereco, string corpo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Google.Responder(endereco, HttpStatusCode.OK, corpo);

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.NaoObtido);
        ConferirSigilo(cenario, resultado);
    }

    [Theory]
    [InlineData("\nresto")]
    [InlineData("\0resto")]
    [InlineData("=invalido")]
    [InlineData(" com-espaco")]
    [InlineData(null)]
    public async Task TokenFederadoInvalido_RecusaAntesDeChamarOIam(string? sufixo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        string? token = sufixo is null ? null : Segredo + sufixo;
        string corpo = JsonSerializer.Serialize(new { access_token = token, expires_in = 3600 });
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, HttpStatusCode.OK, corpo);

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.NaoObtido);
        cenario.Google.Chamadas.Should().ContainSingle().Which.Endereco.Host.Should().Be(GoogleFalso.TrocaDoTokenDoPod);
        ConferirSigilo(cenario, resultado);
    }

    [Fact]
    public async Task RespostaMaiorQueOLimite_ERecusada()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        string corpo = $$"""{"access_token":"{{new string('a', 64 * 1024)}}","expires_in":3600}""";
        cenario.Google.Responder(GoogleFalso.TrocaDaAssinatura, HttpStatusCode.OK, corpo);

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.NaoObtido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ArquivoDoTokenAusenteOuVazio_ViraErroSemChamarNemRegistrarOCaminho(string? conteudo)
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        File.Delete(cenario.ArquivoDoToken);
        if (conteudo is not null)
        {
            await File.WriteAllTextAsync(cenario.ArquivoDoToken, conteudo);
        }

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Error!.Code.Should().Be(AcessoAoGoogleErrorCodes.NaoObtido);
        cenario.Google.Chamadas.Should().BeEmpty();
        cenario.Registros.Texto.Should().NotContain(cenario.ArquivoDoToken);
    }

    [Fact]
    public async Task FalhaNaoEGuardada_EOPedidoSeguinteTentaDeNovo()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        cenario.Google.Responder(GoogleFalso.Assinatura, HttpStatusCode.ServiceUnavailable, "{}");
        await cenario.ObterTokenAsync();

        await cenario.ObterTokenAsync();

        cenario.Google.Chamadas.Should().HaveCount(4);
    }

    [Fact]
    public async Task CancelamentoDeQuemPede_NaoViraFalhaDoGoogle()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        using CancellationTokenSource cancelamento = new();
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, async () =>
        {
            await cancelamento.CancelAsync();
            throw new TaskCanceledException();
        });

        Func<Task> pedir = () => cenario.Provedores.PedirAsync(cancelamento.Token);

        await pedir.Should().ThrowAsync<OperationCanceledException>();
        cenario.Registros.Texto.Should().BeEmpty();
    }

    private static void ConferirSigilo(CenarioDoAcessoAoGoogle cenario, Result<string> resultado)
    {
        string exposto = $"{cenario.Registros.Texto}\n{resultado.Error}";

        foreach (string protegido in Protegidos(cenario))
        {
            exposto.Should().NotContain(protegido);
        }
    }

    private static string[] Protegidos(CenarioDoAcessoAoGoogle cenario) =>
    [
        Segredo,
        GoogleFalso.TokenFederado,
        GoogleFalso.PedidoAssinado,
        GoogleFalso.TokenDeAcesso,
        CenarioDoAcessoAoGoogle.TokenDoPod,
        CenarioDoAcessoAoGoogle.ContaDeServico,
        CenarioDoAcessoAoGoogle.ContaOrganizadora,
        CenarioDoAcessoAoGoogle.Provedor,
        cenario.ArquivoDoToken,
        "googleapis",
    ];

    private static ActivityListener Ouvir(ConcurrentQueue<Activity> atividades)
    {
        ActivityListener ouvinte = new()
        {
            ShouldListenTo = static _ => true,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = static (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = atividades.Enqueue,
        };
        ActivitySource.AddActivityListener(ouvinte);
        return ouvinte;
    }

    private static Activity IniciarAtividade()
    {
        Activity atividade = new Activity("acesso-de-teste").SetIdFormat(ActivityIdFormat.W3C).Start();
        atividade.TraceStateString = "teste=valor";
        atividade.AddBaggage("teste", "valor");
        return atividade;
    }

    private static Exception FalhaDaChamada(CenarioDoAcessoAoGoogle cenario, bool esgotouTempo)
    {
        string mensagem = string.Join(' ', Protegidos(cenario));

        return esgotouTempo ? new TaskCanceledException(mensagem) : new HttpRequestException(mensagem);
    }

    private static void ConferirAtividadesECabecalhos(
        CenarioDoAcessoAoGoogle cenario, ConcurrentQueue<Activity> atividades, Activity atividadeAtual)
    {
        Activity[] observadas = atividades.Where(atividade => atividade.TraceId == atividadeAtual.TraceId).ToArray();
        observadas.Should().Contain(atividadeAtual);
        string texto = string.Join('\n', observadas.Select(TextoDaAtividade));
        texto.Should().NotContainAny(Protegidos(cenario));

        cenario.Google.Chamadas.Should().NotBeEmpty()
            .And.AllSatisfy(chamada => chamada.Cabecalhos
                .Intersect(["traceparent", "tracestate", "baggage"], StringComparer.OrdinalIgnoreCase)
                .Should().BeEmpty());
    }

    private static string TextoDaAtividade(Activity atividade) =>
        $"{atividade.DisplayName} {atividade.OperationName} {atividade.StatusDescription} {string.Join(' ', atividade.TagObjects)} "
        + $"{string.Join(' ', atividade.Baggage)} "
        + $"{string.Join(' ', atividade.Events.Select(static evento => $"{evento.Name} {string.Join(' ', evento.Tags)}"))} "
        + $"{string.Join(' ', atividade.Links.Select(static link => string.Join(' ', link.Tags ?? [])))}";
}

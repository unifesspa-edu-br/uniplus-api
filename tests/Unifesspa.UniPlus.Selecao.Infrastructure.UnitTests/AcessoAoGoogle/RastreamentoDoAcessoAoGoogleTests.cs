namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;

using AwesomeAssertions;

using Google.Protobuf;

using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

public sealed class RastreamentoDoAcessoAoGoogleTests
{
    [Fact]
    public async Task FalhaNoIam_PreservaACorrelacaoERegistraSomenteEtapaEStatus()
    {
        using Activity operacao = IniciarOperacao();
        RastrosColetados coletados = new(operacao.TraceId);
        using CenarioDoAcessoAoGoogle cenario = IniciarCaptura(coletados);
        cenario.Google.Responder(GoogleFalso.Assinatura, HttpStatusCode.Forbidden, """{"error":"segredo-do-pedido"}""");

        await cenario.ObterTokenAsync();

        coletados.Atividades.Should().HaveCount(2).And.AllSatisfy(atividade => ConferirCorrelacao(atividade, operacao));
        Activity falha = coletados.Atividades.Should().ContainSingle(atividade => atividade.Status == ActivityStatusCode.Error).Which;
        ConferirMetadadosDaFalha(falha);
        ConferirOtlp(cenario, operacao, coletados.Atividades);
    }

    [Fact]
    public async Task TrocasBemSucedidas_ExportamOsTresPassosComMetadadosOperacionais()
    {
        using Activity operacao = IniciarOperacao();
        RastrosColetados coletados = new(operacao.TraceId);
        using CenarioDoAcessoAoGoogle cenario = IniciarCaptura(coletados);

        await cenario.ObterTokenAsync();

        coletados.Atividades.Select(atividade => atividade.GetTagItem("uniplus.google.etapa")).Should().Equal(
            "TrocaDoTokenDoPod", "AssinaturaPelaContaDeServico", "TrocaDaAssinaturaPeloTokenDeAcesso");
        coletados.Atividades.Should().AllSatisfy(atividade => ConferirSucesso(atividade, operacao));
        ConferirOtlp(cenario, operacao, coletados.Atividades);
    }

    [Fact]
    public async Task FalhaDeTransporte_ExportaErroSemDetalhesDaExcecao()
    {
        using Activity operacao = IniciarOperacao();
        RastrosColetados coletados = new(operacao.TraceId);
        using CenarioDoAcessoAoGoogle cenario = IniciarCaptura(coletados);
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, static () =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("segredo-da-rede")));

        await cenario.ObterTokenAsync();

        Activity falha = coletados.Atividades.Should().ContainSingle().Which;
        ConferirCorrelacao(falha, operacao);
        falha.Status.Should().Be(ActivityStatusCode.Error);
        falha.TagObjects.Should().ContainSingle().Which.Value.Should().Be("TrocaDoTokenDoPod");
        ConferirOtlp(cenario, operacao, coletados.Atividades);
    }

    [Fact]
    public async Task Cancelamento_ExportaCanceladoSemMensagemDaExcecao()
    {
        using Activity operacao = IniciarOperacao();
        RastrosColetados coletados = new(operacao.TraceId);
        using CenarioDoAcessoAoGoogle cenario = IniciarCaptura(coletados);
        using CancellationTokenSource cancelamento = new();
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, () => CancelarChamadaAsync(cancelamento));
        IAcessoAoGoogle acesso = cenario.Provedores.GetRequiredService<IAcessoAoGoogle>();

        Func<Task> pedir = () => acesso.ObterTokenDeAcessoAsync([CenarioDoAcessoAoGoogle.Escopo], cancelamento.Token);
        await pedir.Should().ThrowAsync<OperationCanceledException>();

        Activity cancelada = coletados.Atividades.Should().ContainSingle().Which;
        ConferirCancelamento(cancelada, operacao);
        ConferirOtlp(cenario, operacao, coletados.Atividades);
    }

    private static async Task<HttpResponseMessage> CancelarChamadaAsync(CancellationTokenSource cancelamento)
    {
        await cancelamento.CancelAsync();
        throw new TaskCanceledException("segredo-do-cancelamento");
    }

    private static CenarioDoAcessoAoGoogle IniciarCaptura(RastrosColetados coletados)
    {
        CenarioDoAcessoAoGoogle cenario = new() { ProcessadorDeRastros = new SimpleActivityExportProcessor(coletados) };
        _ = cenario.Provedores.GetRequiredService<TracerProvider>();
        return cenario;
    }

    private static Activity IniciarOperacao() => new Activity("operacao.de.teste")
        .SetIdFormat(ActivityIdFormat.W3C)
        .SetParentId(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded)
        .Start()
        .AddBaggage("contexto-de-teste", "segredo-do-contexto");

    private static void ConferirCorrelacao(Activity atividade, Activity operacao)
    {
        atividade.TraceId.Should().Be(operacao.TraceId);
        atividade.ParentSpanId.Should().Be(operacao.SpanId);
        atividade.OperationName.Should().Be("google.workspace.autenticar");
        atividade.Events.Should().BeEmpty();
        atividade.StatusDescription.Should().BeNull();
    }

    private static void ConferirMetadadosDaFalha(Activity falha)
    {
        falha.TagObjects.Should().BeEquivalentTo(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["uniplus.google.etapa"] = "AssinaturaPelaContaDeServico",
            ["http.response.status_code"] = 403,
        });
    }

    private static void ConferirSucesso(Activity atividade, Activity operacao)
    {
        ConferirCorrelacao(atividade, operacao);
        atividade.Status.Should().Be(ActivityStatusCode.Ok);
        atividade.TagObjects.Select(tag => tag.Key).Should().BeEquivalentTo("http.response.status_code", "uniplus.google.etapa");
        atividade.GetTagItem("http.response.status_code").Should().Be(200);
    }

    private static void ConferirCancelamento(Activity atividade, Activity operacao)
    {
        ConferirCorrelacao(atividade, operacao);
        atividade.Status.Should().Be(ActivityStatusCode.Unset);
        atividade.TagObjects.Should().BeEquivalentTo(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["uniplus.google.etapa"] = "TrocaDoTokenDoPod",
            ["uniplus.google.cancelado"] = true,
        });
    }

    private static void ConferirOtlp(
        CenarioDoAcessoAoGoogle cenario, Activity operacao, IReadOnlyCollection<Activity> observadas)
    {
        cenario.Provedores.GetRequiredService<TracerProvider>().ForceFlush(5000).Should().BeTrue();
        ByteString traceId = ByteString.CopyFrom(Convert.FromHexString(operacao.TraceId.ToHexString()));
        byte[][] corpos = [.. cenario.ExportacoesOtlp.CorposDeRastro.Where(corpo =>
            SpanOtlp.LerExportacao(corpo).Any(span => span.TraceId.Equals(traceId)))];
        SpanOtlp[] exportados = [.. corpos.SelectMany(SpanOtlp.LerExportacao)];

        exportados.Should().BeEquivalentTo(observadas.Select(SpanOtlp.Esperado));
        corpos.Should().AllSatisfy(ConferirPrivacidadeOtlp);
    }

    private static void ConferirPrivacidadeOtlp(byte[] corpo)
    {
        string texto = Encoding.Latin1.GetString(corpo);
        texto.Should().NotContainAny(
            CenarioDoAcessoAoGoogle.ContaDeServico, CenarioDoAcessoAoGoogle.ContaOrganizadora,
            Uri.EscapeDataString(CenarioDoAcessoAoGoogle.ContaDeServico), CenarioDoAcessoAoGoogle.TokenDoPod,
            GoogleFalso.TokenFederado, GoogleFalso.PedidoAssinado, GoogleFalso.TokenDeAcesso,
            "url.full", "exception.message", "segredo-do-pedido", "segredo-da-rede",
            "segredo-do-cancelamento", "segredo-do-contexto");
    }

    private sealed class RastrosColetados(ActivityTraceId traceId) : BaseExporter<Activity>
    {
        public ConcurrentQueue<Activity> Atividades { get; } = new();

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (Activity atividade in batch)
            {
                if (atividade.TraceId == traceId)
                {
                    Atividades.Enqueue(atividade);
                }
            }

            return ExportResult.Success;
        }
    }
}

namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using OpenTelemetry.Instrumentation.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Observability;

public sealed class RequisicaoSemRastreamentoTests
{
    [Fact(DisplayName = "A chamada marcada não é rastreada")]
    public void DevePermitirRastreamento_RequisicaoMarcada_Recusa()
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, new Uri("https://identidade.exemplo/consulta"));

        RequisicaoSemRastreamento.Marcar(requisicao);

        RequisicaoSemRastreamento.DevePermitirRastreamento(requisicao).Should().BeFalse();
    }

    [Fact(DisplayName = "A chamada não marcada continua rastreada")]
    public void DevePermitirRastreamento_RequisicaoComum_Permite()
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Get, new Uri("https://identidade.exemplo/consulta"));

        RequisicaoSemRastreamento.DevePermitirRastreamento(requisicao).Should().BeTrue();
    }

    [Fact(DisplayName = "O registro da consulta configura o rastreamento das chamadas de saída para pular as marcadas")]
    public void AddContasPorCpf_ConfiguraOFiltroDoRastreamentoDeChamadasDeSaida()
    {
        using CenarioDaConsultaDeConta cenario = CenarioDaConsultaDeConta.Criar();
        using HttpRequestMessage marcada = new(HttpMethod.Post, new Uri("https://identidade.exemplo/consulta"));
        RequisicaoSemRastreamento.Marcar(marcada);

        HttpClientTraceInstrumentationOptions opcoes = cenario.Servico<IOptionsMonitor<HttpClientTraceInstrumentationOptions>>().Get(Options.DefaultName);

        opcoes.FilterHttpRequestMessage.Should().NotBeNull();
        opcoes.FilterHttpRequestMessage!(marcada).Should().BeFalse();
    }

    [Fact(DisplayName = "As chamadas de consulta e de token saem marcadas como sem rastreamento")]
    public async Task ClientesDaConsulta_MarcamAsRequisicoesSemRastreamento()
    {
        using CenarioDaConsultaDeConta cenario = CenarioDaConsultaDeConta.Criar();

        await cenario.Consulta.ObterAsync(CpfDeTeste.Gerar("264813957"), CancellationToken.None);

        cenario.Rede.Requisicoes.Should().HaveCount(2).And.OnlyContain(requisicao => !requisicao.Rastreavel);
    }
}

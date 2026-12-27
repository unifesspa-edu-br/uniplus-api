namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

using Polly;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Registra a geração de PDF. O registro acontece sempre, mesmo sem endereço configurado, para que a API suba onde o
/// serviço está desligado.
/// </summary>
public static class GeradorDePdfRegistration
{
    private const string PoliticaDeConversao = "gerador-de-pdf";

    public static IServiceCollection AddGeradorDePdf(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegistrarOpcoes(services);
        services.AddHttpClient<IGeradorDePdf, GeradorDePdfPeloGotenberg>(ConfigurarCliente)
            .ConfigurePrimaryHttpMessageHandler(ConexaoComServicoExterno.SemSeguirRedirecionamento)
            .RedactLoggedHeaders(static _ => true)
            .AddResilienceHandler(PoliticaDeConversao, ConfigurarRepeticao);

        return services;
    }

    private static void RegistrarOpcoes(IServiceCollection services) =>
        services.AddOptions<GeradorDePdfOptions>()
            .BindConfiguration(GeradorDePdfOptions.SectionName)
            .Validate(
                GeradorDePdfOptions.EnderecoEhValido,
                "GeradorDePdf:Endereco precisa ser uma URI absoluta http ou https, ou ficar em branco.")
            .Validate(
                GeradorDePdfOptions.TemposSaoValidos,
                "GeradorDePdf:TempoPorTentativa vai de 1 a 180 segundos, e GeradorDePdf:TempoTotal, do tempo por tentativa a 10 minutos.")
            .Validate(
                GeradorDePdfOptions.RepeticaoEhValida,
                "GeradorDePdf:MaximoDeRepeticoes vai de 1 a 3, e GeradorDePdf:EsperaAntesDeRepetir, de 0 a 30 segundos.")
            .Validate(
                GeradorDePdfOptions.TamanhosSaoValidos,
                "GeradorDePdf:TamanhoMaximoDoPedidoEmBytes vai de 1 a 16000000, e GeradorDePdf:TamanhoMaximoDoPdfEmBytes, de 1 a 20971520.")
            .ValidateOnStart();

    // O tempo limite do próprio cliente fica desligado: ele não segue o relógio do contêiner nem alcança a leitura do PDF.
    // Quem limita o tempo é a política, por tentativa, e o gerador, no total.
    private static void ConfigurarCliente(IServiceProvider provedor, HttpClient cliente)
    {
        GeradorDePdfOptions opcoes = provedor.GetRequiredService<IOptions<GeradorDePdfOptions>>().Value;
        cliente.Timeout = Timeout.InfiniteTimeSpan;

        if (opcoes.TemEndereco)
        {
            cliente.BaseAddress = new Uri($"{opcoes.Endereco!.Trim().TrimEnd('/')}/", UriKind.Absolute);
        }
    }

    private static void ConfigurarRepeticao(
        ResiliencePipelineBuilder<HttpResponseMessage> construtor, ResilienceHandlerContext contexto)
    {
        GeradorDePdfOptions opcoes = contexto.ServiceProvider.GetRequiredService<IOptions<GeradorDePdfOptions>>().Value;
        construtor.TimeProvider = contexto.ServiceProvider.GetRequiredService<TimeProvider>();

        construtor
            .AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = opcoes.MaximoDeRepeticoes,
                Delay = opcoes.EsperaAntesDeRepetir,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = static tentativa => ValueTask.FromResult(ValeRepetir(tentativa.Outcome)),
            })
            .AddTimeout(opcoes.TempoPorTentativa);
    }

    private static bool ValeRepetir(Outcome<HttpResponseMessage> desfecho) =>
        desfecho.Exception is HttpRequestException
        || desfecho.Result?.StatusCode == HttpStatusCode.ServiceUnavailable;
}

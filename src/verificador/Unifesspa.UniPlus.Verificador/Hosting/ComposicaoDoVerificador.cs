namespace Unifesspa.UniPlus.Verificador.Hosting;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Minio;

using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.Verificacao;

using Wolverine;

/// <summary>
/// Monta o host do verificador de arquivos: tudo que o executável registra, sem conectar a RabbitMQ, MinIO ou clamd, que
/// só conectam quando o host é iniciado. O executável e os testes constroem o host por esta mesma operação.
/// </summary>
public static partial class ComposicaoDoVerificador
{
    private const string EnderecoDeMetricas = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>Constrói o host, sem iniciá-lo.</summary>
    /// <param name="argumentos">Os argumentos da linha de comando, que também podem trazer configuração.</param>
    /// <param name="relogio">O relógio único do processo, escolhido por quem o executa.</param>
    /// <exception cref="OptionsValidationException">As opções do verificador estão incompletas ou inválidas.</exception>
    public static IHost Construir(string[] argumentos, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(argumentos);
        RegistrarRelogioELog(builder, relogio);
        VerificadorOptions opcoes = OpcoesValidadas(builder.Configuration);
        RegistrarServicos(builder, opcoes);

        IHost host = builder.Build();
        if (!opcoes.Armazenamento.TermosConfigurados)
        {
            AvisarTermosIndisponiveis(host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ComposicaoDoVerificador)));
        }

        return host;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "O armazenamento dos termos da banca está indisponível por configuração incompleta.")]
    private static partial void AvisarTermosIndisponiveis(ILogger logger);

    private static void RegistrarServicos(HostApplicationBuilder builder, VerificadorOptions opcoes)
    {
        // Confere os códigos dos enums de todo projeto do Uni+ que o verificador alcança, antes de o host iniciar o
        // runtime do Wolverine e os demais serviços (ADR-0176).
        builder.Services.AddHostedService(_ => new ConferenciaDosEnumsDeContratoNaSubida(typeof(ComposicaoDoVerificador).Assembly));
        builder.Services.AddSingleton(Options.Create(opcoes));
        RegistrarArmazenamentoEAntivirus(builder.Services);
        RegistrarLeituraDoPdf(builder.Services);
        RegistrarObservabilidade(builder);
        builder.Services.AddWolverine(wolverine => ConfiguracaoDoWolverine.Configurar(wolverine, opcoes));
    }

    // Relógio único do processo; quem executa o processo escolhe o do sistema, em microssegundos como o banco os persiste.
    private static void RegistrarRelogioELog(HostApplicationBuilder builder, TimeProvider relogio)
    {
        builder.Services.Replace(ServiceDescriptor.Singleton(relogio));
        builder.Logging.AddJsonConsole();
    }

    private static VerificadorOptions OpcoesValidadas(ConfigurationManager configuracao)
    {
        VerificadorOptions opcoes = configuracao.GetSection(VerificadorOptions.SectionName).Get<VerificadorOptions>() ?? new VerificadorOptions();
        ValidateOptionsResult validacao = new ValidadorDasOpcoes().Validate(Options.DefaultName, opcoes);

        return validacao.Failed
            ? throw new OptionsValidationException(Options.DefaultName, typeof(VerificadorOptions), validacao.Failures)
            : opcoes;
    }

    private static void RegistrarArmazenamentoEAntivirus(IServiceCollection servicos)
    {
        servicos.AddSingleton<IMinioClient>(ClienteDoMinio);
        servicos.AddSingleton<IArmazenamentoPorDestino, ArmazenamentoMinioPorDestino>();
        servicos.AddSingleton<IClamd, ClamdClient>();
    }

    // Uma só instância no serviço: é ela que mantém um processo de leitura por vez.
    private static void RegistrarLeituraDoPdf(IServiceCollection servicos)
    {
        servicos.AddSingleton<ProcessoDeLeitura>();
        servicos.AddSingleton<IConferenciaDaSenhaDoPdf, ConferenciaDaSenhaEmProcessoSeparado>();
    }

    // Registrado por fábrica: o contêiner descarta o cliente do MinIO ao encerrar.
    private static IMinioClient ClienteDoMinio(IServiceProvider provedor)
    {
        ArmazenamentoOptions armazenamento = provedor.GetRequiredService<IOptions<VerificadorOptions>>().Value.Armazenamento;

        return new MinioClient()
            .WithEndpoint(armazenamento.Endpoint)
            .WithCredentials(armazenamento.AccessKey, armazenamento.SecretKey)
            .WithSSL(armazenamento.UsarSsl)
            .Build();
    }

    private static void RegistrarObservabilidade(HostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<MetricasDoVerificador>();
        builder.Services.AddHostedService<IdadeDaBaseWorker>();

        if (!string.IsNullOrWhiteSpace(builder.Configuration[EnderecoDeMetricas]))
        {
            ExportarMetricas(builder.Services);
        }
    }

    private static void ExportarMetricas(IServiceCollection servicos) =>
        servicos.AddOpenTelemetry()
            .ConfigureResource(recurso => recurso.AddService("uniplus-verificador", serviceNamespace: "uniplus"))
            .WithMetrics(metricas => metricas
                .AddMeter(MetricasDoVerificador.NomeDoMedidor)
                .AddMeter("Wolverine")
                .AddRuntimeInstrumentation()
                .AddOtlpExporter());
}

namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine;
using Wolverine.Configuration;
using Wolverine.Postgresql.Transport;
using Wolverine.Runtime;
using Wolverine.Util;

public sealed class RoteamentoDoEnvioDeEmailTests
{
    [Fact(DisplayName = "Sem teto configurado, três envios ficam com a fila comum e dois com a de prazo curto")]
    public void ConfigurarRouting_SemConfiguracao_ListenerComOPadrao()
    {
        ListenerDaFila(Configuracao(null)).MaxDegreeOfParallelism.Should().Be(new EmailSmtpOptions().EnviosSimultaneos - 2);
        ListenerDaFila(Configuracao(null), "email_codigo").MaxDegreeOfParallelism.Should().Be(2);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("2", 2)]
    public void ConfigurarRouting_SemReserva_ConsomeAsDuasFilas(string valor, int total)
    {
        ListenerDaFila(Configuracao(valor)).MaxDegreeOfParallelism.Should().Be(total);
        Endpoint anterior = ListenerDaFila(Configuracao(valor), "email_codigo");
        anterior.IsListener.Should().BeTrue();
        anterior.MaxDegreeOfParallelism.Should().Be(1);
    }

    [Fact(DisplayName = "O teto configurado é o paralelismo efetivo do listener da fila de e-mail")]
    public void ConfigurarRouting_TetoConfigurado_AplicadoAoListener()
    {
        Endpoint listener = ListenerDaFila(Configuracao("3"));

        listener.IsListener.Should().BeTrue();
        listener.MaxDegreeOfParallelism.Should().Be(1);
        ListenerDaFila(Configuracao("3"), "email_codigo").MaxDegreeOfParallelism.Should().Be(2);
    }

    [Theory(DisplayName = "Teto inválido impede a subida antes de chegar ao Wolverine")]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("21")]
    public void ConfigurarRouting_TetoInvalido_Falha(string teto)
    {
        Action configuracao = () => ListenerDaFila(Configuracao(teto));

        configuracao.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("EnviosSimultaneos");
    }

    [Fact]
    public void ConfigurarRouting_TipoDeMensagem_RoteiaSomenteReferencia()
    {
        Endpoint fila = ListenerDaFila(Configuracao(null));
        fila.Subscriptions.Select(s => s.Match).Should().Contain(typeof(EntregarEmail).ToMessageTypeName())
            .And.NotContain(typeof(EnviarEmail).ToMessageTypeName());
    }

    private static Endpoint ListenerDaFila(IConfiguration configuracao, string fila = "email_envio")
    {
        WolverineOptions opts = new();
        EnvioDeEmailServiceCollectionExtensions.ConfigurarRoutingDeEmail(opts, configuracao);

        Endpoint listener = opts.Transports.GetOrCreate<PostgresqlTransport>().Endpoints()
            .Single(e => e.Uri == new Uri($"postgresql://{fila}/"));

        // A configuração do listener é aplicada na compilação do endpoint, na subida do Wolverine; sem compilar, o teste
        // leria o padrão e não o efetivo.
        IWolverineRuntime runtime = Substitute.For<IWolverineRuntime>();
        runtime.Options.Returns(opts);
        listener.Compile(runtime);

        return listener;
    }

    private static IConfiguration Configuracao(string? teto) => new ConfigurationBuilder()
        .AddInMemoryCollection(teto is null ? [] : [new($"{EmailSmtpOptions.SectionName}:EnviosSimultaneos", teto)])
        .Build();
}

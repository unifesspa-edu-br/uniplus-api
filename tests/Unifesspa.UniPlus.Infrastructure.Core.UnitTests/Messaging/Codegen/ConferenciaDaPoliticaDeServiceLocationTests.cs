namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Messaging.Codegen;

using AwesomeAssertions;

using JasperFx;
using JasperFx.CodeGeneration.Model;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging.Codegen;

using Wolverine;

public sealed class ConferenciaDaPoliticaDeServiceLocationTests
{
    [Fact(DisplayName = "Dependência interna sem opt-in identifica a mensagem sem carregar código compilado")]
    public void Conferir_DependenteInternaSemOptIn_IdentificaMensagem()
    {
        using IHost host = HostDeServiceLocation.Criar(false).Build();
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(host.Services);
        resultado.Ofensores.Should().ContainSingle().Which.Origem.Should().Contain(nameof(MensagemDeServiceLocation));
    }

    [Fact(DisplayName = "Dependência interna com opt-in não produz ofensor")]
    public void Conferir_DependenteInternaComOptIn_NaoIdentificaOfensor()
    {
        using IHost host = HostDeServiceLocation.Criar(true).Build();
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(host.Services);
        resultado.Ofensores.Should().BeEmpty();
        resultado.Verificadas.Should().Be(1);
    }

    [Fact(DisplayName = "Comando recusa política diferente de NotAllowed")]
    public async Task Comando_PoliticaDiferente_Recusa()
    {
        using IHost host = HostDeServiceLocation.Criar(true, ServiceLocationPolicy.AlwaysAllowed).Build();
        int resultado = await host.RunJasperFxCommands(["conferir-service-location"]);
        resultado.Should().NotBe(0);
    }

    [Fact(DisplayName = "Comando pelo nome recusa dependência sem opt-in")]
    public async Task Comando_SemOptIn_Recusa()
    {
        using IHost host = HostDeServiceLocation.Criar(false).Build();
        int resultado = await host.RunJasperFxCommands(["conferir-service-location"]);
        resultado.Should().NotBe(0);
    }

    [Fact(DisplayName = "Comando pelo nome aceita dependência com opt-in")]
    public async Task Comando_ComOptIn_Aceita()
    {
        using IHost host = HostDeServiceLocation.Criar(true).Build();
        int resultado = await host.RunJasperFxCommands(["conferir-service-location"]);
        resultado.Should().Be(0);
    }

    [Fact(DisplayName = "Fábrica scoped sem opt-in identifica o comando sem executar o handler")]
    public void Conferir_FactoryScopedSemOptIn_IdentificaCommandSemExecutarHandler()
    {
        using IHost host = CriarHostComFactory(false);
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(host.Services);
        resultado.Ofensores.Should().ContainSingle().Which.Origem.Should().Contain(nameof(CommandDeTeste));
        host.Services.GetRequiredService<EstadoDoHandler>().Executado.Should().BeFalse();
    }

    [Fact(DisplayName = "Fábrica scoped com opt-in não produz ofensor")]
    public void Conferir_FactoryScopedComOptIn_NaoIdentificaOfensores()
    {
        using IHost host = CriarHostComFactory(true);
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(host.Services);
        resultado.Ofensores.Should().BeEmpty();
        resultado.Verificadas.Should().Be(1);
    }

    [Fact(DisplayName = "Uma chain ofensora entre chains sem service location não contamina as demais")]
    public void Conferir_TresChainsComUmaOfensora_IdentificaApenasUmOfensor()
    {
        using IHost host = CriarHostComTresChains();
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(host.Services);

        resultado.Ofensores.Should().ContainSingle().Which.Origem.Should().Contain(nameof(MensagemDeServiceLocation));
        resultado.Verificadas.Should().Be(3);
    }

    private static IHost CriarHostComTresChains() => Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddScoped<IPortaDeTeste, ImplementacaoInterna>())
            .UseWolverine(opcoes =>
            {
                opcoes.Discovery.DisableConventionalDiscovery();
                opcoes.Discovery.IncludeType(typeof(HandlerDeServiceLocation));
                opcoes.Discovery.IncludeType(typeof(HandlerSemDependencia));
                opcoes.Discovery.IncludeType(typeof(OutroHandlerSemDependencia));
                opcoes.ServiceLocationPolicy = ServiceLocationPolicy.NotAllowed;
            }).Build();

    public sealed record MensagemSemDependencia;

    public static class HandlerSemDependencia
    {
        public static string Handle(MensagemSemDependencia mensagem) => "ok";
    }

    public sealed record OutraMensagemSemDependencia;

    public static class OutroHandlerSemDependencia
    {
        public static string Handle(OutraMensagemSemDependencia mensagem) => "ok";
    }

    private static IHost CriarHostComFactory(bool optIn) => Host.CreateDefaultBuilder()
        .ConfigureServices(services =>
        {
            services.AddSingleton<EstadoDoHandler>();
            services.AddScoped<IDependenciaDeTeste>(sp => sp.GetRequiredService<EstadoDoHandler>());
        })
        .UseWolverine(opcoes =>
        {
            opcoes.Discovery.DisableConventionalDiscovery();
            opcoes.Discovery.IncludeType(typeof(ExecutorDoCommandDeTeste));
            opcoes.ServiceLocationPolicy = ServiceLocationPolicy.NotAllowed;
            if (optIn)
            {
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IDependenciaDeTeste>();
            }
        }).Build();

    public sealed record CommandDeTeste;

    public interface IDependenciaDeTeste
    {
        void RegistrarExecucao();
    }

    public sealed class EstadoDoHandler : IDependenciaDeTeste
    {
        public bool Executado { get; private set; }

        public void RegistrarExecucao() => Executado = true;
    }

    public static class ExecutorDoCommandDeTeste
    {
        public static string Handle(CommandDeTeste command, IDependenciaDeTeste dependencia)
        {
            ArgumentNullException.ThrowIfNull(command);
            ArgumentNullException.ThrowIfNull(dependencia);
            dependencia.RegistrarExecucao();
            return "ok";
        }
    }
}

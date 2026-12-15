using JasperFx.CommandLine;

[assembly: JasperFx.JasperFxAssembly]

namespace Unifesspa.UniPlus.Infrastructure.Core.Messaging.Codegen;

using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;

using Microsoft.Extensions.Hosting;

[Description("Confere a política de service location do código gerado", Name = "conferir-service-location")]
public sealed class ConferirServiceLocationDoCodigoGerado : JasperFxAsyncCommand<NetCoreInput>
{
    public override Task<bool> Execute(NetCoreInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        bool anterior = DynamicCodeBuilder.WithinCodegenCommand;
        DynamicCodeBuilder.WithinCodegenCommand = true;
        try
        {
            using IHost host = input.HostBuilder.Build();
            return Task.FromResult(Conferir(host.Services));
        }
        finally
        {
            DynamicCodeBuilder.WithinCodegenCommand = anterior;
        }
    }

    private static bool Conferir(IServiceProvider services)
    {
        if (ConferenciaDaPoliticaDeServiceLocation.PoliticaEfetiva(services) != ServiceLocationPolicy.NotAllowed)
        {
            Console.Error.WriteLine("A montagem foi recusada: a política de service location deve ser NotAllowed (ADR-0098).");
            return false;
        }
        ResultadoDaConferenciaDeServiceLocation resultado = ConferenciaDaPoliticaDeServiceLocation.Conferir(services);
        foreach (OfensorDeServiceLocation ofensor in resultado.Ofensores)
        {
            EscreverOfensor(ofensor);
        }
        return resultado.Ofensores.Count == 0;
    }

    private static void EscreverOfensor(OfensorDeServiceLocation ofensor)
    {
        Console.Error.WriteLine($"A montagem foi recusada: {ofensor.Origem} exige service location sem opt-in ({ofensor.Detalhe}). Torne o tipo público, registre-o por interface com AddScoped<TInterface, TImpl>(), ou declare AlwaysUseServiceLocationFor<T>() no *CodegenRegistration do módulo (ADR-0098).");
    }
}

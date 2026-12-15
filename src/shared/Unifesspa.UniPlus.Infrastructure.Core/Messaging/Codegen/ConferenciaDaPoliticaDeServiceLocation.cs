namespace Unifesspa.UniPlus.Infrastructure.Core.Messaging.Codegen;

using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;

using Microsoft.Extensions.DependencyInjection;

using Wolverine.Configuration;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

public static class ConferenciaDaPoliticaDeServiceLocation
{
    public static ServiceLocationPolicy PoliticaEfetiva(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.GetRequiredService<IWolverineRuntime>().Options.ServiceLocationPolicy;
    }

    public static ResultadoDaConferenciaDeServiceLocation Conferir(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        List<OfensorDeServiceLocation> ofensores = [];
        int verificadas = 0;
        IServiceVariableSource? fonte = services.GetService<IServiceVariableSource>();
        foreach (ICodeFileCollection colecao in services.GetServices<ICodeFileCollection>())
        {
            foreach (ICodeFile arquivo in colecao.BuildFiles())
            {
                ConferirArquivo(arquivo, colecao, fonte, services, ofensores);
                verificadas++;
            }
        }
        return new ResultadoDaConferenciaDeServiceLocation(verificadas, ofensores);
    }

    private static void ConferirArquivo(ICodeFile arquivo, ICodeFileCollection colecao,
        IServiceVariableSource? fonte, IServiceProvider services, List<OfensorDeServiceLocation> ofensores)
    {
        GeneratedAssembly assembly = colecao.StartAssembly(colecao.Rules);
        arquivo.AssembleTypes(assembly);
        assembly.GenerateCode(colecao is ICodeFileCollectionWithServices ? fonte : null);
        ServiceLocationReport[] relatorios = fonte?.ServiceLocations() ?? [];
        try
        {
            arquivo.AssertServiceLocationsAreAllowed(relatorios, services);
        }
        catch (InvalidServiceLocationException ex)
        {
            string nome = arquivo is HandlerChain cadeia ? (cadeia.MessageType.FullName ?? cadeia.MessageType.Name) : arquivo.FileName;
            ofensores.Add(new OfensorDeServiceLocation(nome, ex.Message));
        }
    }
}

public sealed record ResultadoDaConferenciaDeServiceLocation(int Verificadas, IReadOnlyList<OfensorDeServiceLocation> Ofensores);

public sealed record OfensorDeServiceLocation(string Origem, string Detalhe);

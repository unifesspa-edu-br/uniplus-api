namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

internal static class ProtecaoDaAgendaDeTeste
{
    private static readonly ServiceProvider Servicos = Criar();
    internal static IUniPlusEncryptionService Cifra => Servicos.GetRequiredService<IUniPlusEncryptionService>();
    internal static IUniPlusBlindIndexService Indice => Servicos.GetRequiredService<IUniPlusBlindIndexService>();

    private static ServiceProvider Criar()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        servicos.AddUniPlusEncryption(configure: options =>
        {
            options.Provider = "local";
            options.LocalKey = Convert.ToBase64String(new byte[32]);
        });
        return servicos.BuildServiceProvider();
    }
}

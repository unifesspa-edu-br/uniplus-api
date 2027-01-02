namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.RegistrosDeAcesso;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>O que o teste da recusa na leitura observa e interrompe no host alterado.</summary>
internal static class RecusaNaLeituraDeTeste
{
    /// <summary>As decisões que o host gravou sobre a pessoa, na ordem da gravação.</summary>
    public static (string Permissao, bool Permitido, Guid? ResourceId)[] Registros(
        WebApplicationFactory<HostAssemblyMarker> host, string contaId) =>
        [.. host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.AtorContaId == contaId)
            .Select(static r => (r.Permissao, r.Permitido, r.ResourceId))];

    /// <summary>
    /// A permissão é retirada depois da entrada, e o registro grava as decisões permitidas e deixa de gravar as recusas.
    /// </summary>
    public static LeiturasDasConcessoes RetirarConcessoesSemGravarAsRecusas(IServiceCollection services)
    {
        services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(
            static sp => new RegistroDeRecusasIndisponivel(sp.GetRequiredService<RegistroDeDecisoesDeTeste>())));
        return services.RetirarConcessoesDepoisDaPrimeiraLeitura();
    }

    private sealed class RegistroDeRecusasIndisponivel(IRegistroOperacionalRestrito registro) : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static r => !r.Permitido)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"))
                : registro.RegistrarAsync(registros, cancellationToken);
    }
}

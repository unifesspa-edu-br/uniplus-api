namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>A interrupção que uma consulta de inscrições sofre quando o registro da leitura não grava.</summary>
internal static class AcessoInterrompidoDeTeste
{
    /// <summary>O registro de acesso deixa de gravar quando o registro é de uma inscrição.</summary>
    public static void RecusarRegistroDeInscricao(this IServiceCollection services) =>
        services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(
            static sp => new RegistroDeInscricaoIndisponivel(sp.GetRequiredService<RegistroDeDecisoesDeTeste>())));

    private sealed class RegistroDeInscricaoIndisponivel(IRegistroOperacionalRestrito registro) : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static r => r.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker fora"))
                : registro.RegistrarAsync(registros, cancellationToken);
    }
}

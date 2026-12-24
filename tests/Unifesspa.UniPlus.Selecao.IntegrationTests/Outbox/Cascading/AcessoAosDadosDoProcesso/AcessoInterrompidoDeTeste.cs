namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As duas interrupções que uma consulta de inscrições sofre depois que o filtro da rota a permitiu.</summary>
internal static class AcessoInterrompidoDeTeste
{
    /// <summary>O registro de acesso deixa de gravar quando o registro é de uma inscrição.</summary>
    public static void RecusarRegistroDeInscricao(this IServiceCollection services) =>
        services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(
            static sp => new RegistroDeInscricaoIndisponivel(sp.GetRequiredService<RegistroDeDecisoesDeTeste>())));

    /// <summary>A pessoa perde as concessões depois da primeira leitura delas, que é a do filtro.</summary>
    public static LeiturasDasConcessoes RetirarConcessoesDepoisDaPrimeiraLeitura(this IServiceCollection services)
    {
        LeiturasDasConcessoes leituras = new();
        services.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IConcessoesAtivasDoSujeito>(sp =>
            new ConcessoesRetiradas(ActivatorUtilities.CreateInstance<ConcessoesAtivasDoSujeito>(sp), leituras)));
        return leituras;
    }

    private sealed class RegistroDeInscricaoIndisponivel(IRegistroOperacionalRestrito registro) : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static r => r.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker fora"))
                : registro.RegistrarAsync(registros, cancellationToken);
    }

    private sealed class ConcessoesRetiradas(IConcessoesAtivasDoSujeito gravadas, LeiturasDasConcessoes leituras) : IConcessoesAtivasDoSujeito
    {
        public Task<IReadOnlyList<ConcessaoAtiva>> ListarAsync(UsuarioRef pessoa, CancellationToken cancellationToken) =>
            leituras.EhAPrimeira() ? gravadas.ListarAsync(pessoa, cancellationToken) : Task.FromResult<IReadOnlyList<ConcessaoAtiva>>([]);
    }
}

internal sealed class LeiturasDasConcessoes
{
    private int _total;

    public int Total => _total;

    public bool EhAPrimeira() => Interlocked.Increment(ref _total) == 1;
}

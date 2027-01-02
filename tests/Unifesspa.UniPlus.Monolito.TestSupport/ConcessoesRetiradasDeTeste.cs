namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Repositories;

/// <summary>A interrupção que uma consulta sofre quando a permissão deixa de valer depois que o filtro da rota a permitiu.</summary>
public static class ConcessoesRetiradasDeTesteExtensions
{
    /// <summary>
    /// A pessoa perde as concessões depois da primeira leitura delas, que é a do filtro. Serve a quem tem a permissão
    /// principal da rota: com a alternativa, o filtro lê as concessões duas vezes, e a segunda já vem vazia.
    /// </summary>
    public static LeiturasDasConcessoes RetirarConcessoesDepoisDaPrimeiraLeitura(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        LeiturasDasConcessoes leituras = new();
        services.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IConcessoesAtivasDoSujeito>(sp =>
            new ConcessoesRetiradas(ActivatorUtilities.CreateInstance<ConcessoesAtivasDoSujeito>(sp), leituras)));
        return leituras;
    }

    private sealed class ConcessoesRetiradas(IConcessoesAtivasDoSujeito gravadas, LeiturasDasConcessoes leituras) : IConcessoesAtivasDoSujeito
    {
        public Task<IReadOnlyList<ConcessaoAtiva>> ListarAsync(UsuarioRef pessoa, CancellationToken cancellationToken) =>
            leituras.EhAPrimeira() ? gravadas.ListarAsync(pessoa, cancellationToken) : Task.FromResult<IReadOnlyList<ConcessaoAtiva>>([]);
    }
}

/// <summary>Quantas vezes as concessões da pessoa foram lidas no host alterado.</summary>
public sealed class LeiturasDasConcessoes
{
    private int _total;

    /// <summary>O total de leituras até o momento.</summary>
    public int Total => _total;

    /// <summary>Conta mais uma leitura e diz se ela é a primeira.</summary>
    public bool EhAPrimeira() => Interlocked.Increment(ref _total) == 1;
}

namespace Unifesspa.UniPlus.Discentes.API;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Discentes.Infrastructure.Sigaa;
using Unifesspa.UniPlus.Discentes.Infrastructure.Sincronizacao;

using Wolverine;

/// <summary>
/// Declara quais portas do módulo Discentes são obtidas do contêiner em tempo de execução,
/// em vez de construídas pelo código gerado (ADR-0098).
/// </summary>
/// <remarks>
/// O cliente SIGAA depende da interface Refit interna <c>ISigaaVinculoDiscenteApi</c>,
/// cujo cliente tipado é registrado por fábrica; tornar a implementação pública não resolve.
/// O gravador de vínculos e o registro de execuções têm implementações internas que o teste
/// da sincronização troca por instância única (ADR-0098, item 3 da ordem de preferência).
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Referenciado pelo composition root (host do monólito modular) fora deste assembly.")]
public static class DiscentesCodegenRegistration
{
    public static void ConfigurarCodegenWolverine(WolverineOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);

        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroDeExecucoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ISigaaVinculoDiscenteClient>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGravadorDeVinculos>();
    }
}

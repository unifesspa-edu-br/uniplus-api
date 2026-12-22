namespace Unifesspa.UniPlus.Ingresso.API;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Contracts;

using Wolverine;

/// <summary>Os opt-ins de geração de código do barramento para os handlers do Ingresso (ADR-0098).</summary>
public static class IngressoCodegenRegistration
{
    public static void ConfigurarCodegenWolverine(WolverineOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);

        // Portas da Seleção e da autorização, implementadas por tipos internos.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IFaseNaVersaoVigente>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcessoNaFaseDoProcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IInscricoesAConvocar>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVerificadorDeAcesso>();
    }
}

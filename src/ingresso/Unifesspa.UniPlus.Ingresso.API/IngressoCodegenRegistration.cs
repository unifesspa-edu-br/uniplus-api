namespace Unifesspa.UniPlus.Ingresso.API;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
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
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAtoDaChamada>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcessoNaFaseDoProcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVerificadorDeAcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<INumerosDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVinculoDosConvocados>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConsultaDoVinculoDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IChamadasDaFaseReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IClassificacaoDefinitivaPublicada>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IIdentificacaoDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAnalisesSemBancaDosConvocados>();
    }
}

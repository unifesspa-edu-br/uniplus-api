namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As causas e as partes que ficaram sem julgamento.</summary>
internal readonly record struct Veredicto(
    IReadOnlyList<FieldError> Causas, IReadOnlyList<FaseOuEtapaCitada> FasesEEtapasRecusadas, bool AindaNaoSeAplica)
{
    internal bool Indeterminado => AindaNaoSeAplica || FasesEEtapasRecusadas.Count > 0;

    internal bool Conforme => Causas.Count == 0 && !Indeterminado;

    internal static Veredicto Atendido => new([], [], false);

    internal static Veredicto SemJulgar => new([], [], true);

    internal ItemConformidade NoItem(string codigo, string dimensao, string mensagem) =>
        new(codigo, dimensao, FaseOuEtapaCitada.ComParteRecusada(mensagem, FasesEEtapasRecusadas), Conforme);

    internal static Veredicto SemJulgarPor(IReadOnlyList<FaseOuEtapaCitada> partes) => new([], partes, false);

    internal static Veredicto Com(IReadOnlyList<FieldError> causas, IReadOnlyList<FaseOuEtapaCitada> partes) => new(causas, partes, false);

    internal static Veredicto Recusado(IReadOnlyList<FieldError> causas) => new(causas, [], false);
}

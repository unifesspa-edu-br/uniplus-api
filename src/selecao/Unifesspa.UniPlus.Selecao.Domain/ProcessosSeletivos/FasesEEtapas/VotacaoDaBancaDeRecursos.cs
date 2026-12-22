namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Se a banca dedicada ao recurso de 1ª instância pode decidir por uma só pessoa, sem votação. Pode quando toda decisão que ela
/// julga foi tomada por banca de ato individual; basta uma decisão de banca com votação, ou sem banca que a tenha avaliado, para
/// a votação ser exigida.
/// </summary>
internal static class VotacaoDaBancaDeRecursos
{
    internal enum Situacao
    {
        Exigida,
        Dispensada,

        /// <summary>A leitura recusou parte do que decide, ou a banca que avaliou não declara como delibera.</summary>
        Indeterminada,
    }

    internal static Situacao Da(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens)
    {
        if (!banca.Tipo.JulgaAPrimeiraInstancia)
        {
            return Situacao.Exigida;
        }

        Situacao[] dosItens = [.. itens.Where(item => EJulgadoPor(item, banca)).Select(DoItem)];

        return dosItens.Length == 0 || dosItens.Contains(Situacao.Exigida) ? Situacao.Exigida
            : dosItens.Contains(Situacao.Indeterminada) ? Situacao.Indeterminada
            : Situacao.Dispensada;
    }

    // Por identidade: duas bancas de lugares diferentes podem ter os mesmos valores.
    internal static bool EJulgadoPor(QuemJulgaORecurso.ItemJulgado item, BancaDeclarada banca) =>
        item.Decisao.DedicadasQueJulgam.Any(dedicada => ReferenceEquals(dedicada, banca));

    private static Situacao DoItem(QuemJulgaORecurso.ItemJulgado item)
    {
        if (item.Indeterminado)
        {
            return Situacao.Indeterminada;
        }

        if (item.Avaliadoras.Count == 0 || item.Avaliadoras.Any(static avaliadora => avaliadora.Regra is { Modo: not ModoDeDeliberacao.AtoIndividual }))
        {
            return Situacao.Exigida;
        }

        return item.Avaliadoras.Any(static avaliadora => avaliadora.Regra is null) ? Situacao.Indeterminada : Situacao.Dispensada;
    }
}

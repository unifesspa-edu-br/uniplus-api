namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que torna uma nota de área maior que outra: o valor e, no empate, ter feito a prova.</summary>
internal static class OrdemDaNotaDaArea
{
    internal static (decimal Nota, bool FezAProva) De(AreaDaAvaliacao area) => (area.Nota, area.Situacao == SituacaoDaProvaNoEnem.Presente);
}

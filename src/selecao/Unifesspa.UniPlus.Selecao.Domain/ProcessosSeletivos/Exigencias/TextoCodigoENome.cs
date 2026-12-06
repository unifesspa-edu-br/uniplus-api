namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class TextoCodigoENome
{
    internal static string Descrever(string codigo, string nome) =>
        $"{CaracteresInvisiveis.ParaEco(codigo, TextoCongelado.TamanhoMaximoEcoado)} — {CaracteresInvisiveis.ParaEco(nome, TextoCongelado.TamanhoMaximoEcoado)}";
}

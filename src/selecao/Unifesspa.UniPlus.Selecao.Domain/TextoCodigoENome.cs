namespace Unifesspa.UniPlus.Selecao.Domain;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;

internal static class TextoCodigoENome
{
    internal static string Descrever(string codigo, string nome) => $"{codigo} — {nome}";

    internal static string DescreverCodigoENome(string codigo, string nome) =>
        Descrever(CaracteresInvisiveis.ParaEco(codigo, TextoCongelado.TamanhoMaximoEcoado),
            CaracteresInvisiveis.ParaEco(nome, TextoCongelado.TamanhoMaximoEcoado));
}

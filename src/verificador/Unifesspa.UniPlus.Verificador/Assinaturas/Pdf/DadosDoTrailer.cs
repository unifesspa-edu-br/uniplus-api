namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>O que o fim de um PDF, ou de uma revisão dele, declara sobre o documento inteiro.</summary>
/// <param name="Size">Quantos números de objeto o documento já usou, contando o zero.</param>
/// <param name="PrimeiroId">O identificador que o PDF recebeu ao ser criado; o segundo muda a cada gravação e não entra aqui.</param>
public sealed record DadosDoTrailer(
    int Size, ValorDoPdf.Referencia Root, ValorDoPdf.Referencia? Info, ValorDoPdf.Texto? PrimeiroId)
{
    /// <exception cref="FormatException">Quando falta um valor obrigatório ou algum é de outro tipo.</exception>
    public static DadosDoTrailer De(ValorDoPdf.Dicionario trailer)
    {
        ArgumentNullException.ThrowIfNull(trailer);

        return new DadosDoTrailer(
            trailer.InteiroObrigatorio("Size"),
            trailer.Obrigatorio<ValorDoPdf.Referencia>("Root"),
            trailer.Facultativo<ValorDoPdf.Referencia>("Info"),
            LerPrimeiroId(trailer.Facultativo<ValorDoPdf.Lista>("ID")));
    }

    private static ValorDoPdf.Texto? LerPrimeiroId(ValorDoPdf.Lista? id) =>
        id?.Itens switch
        {
            null => null,
            [ValorDoPdf.Texto primeiro, ValorDoPdf.Texto] => primeiro,
            _ => throw new FormatException("O identificador do PDF não tem dois textos."),
        };
}

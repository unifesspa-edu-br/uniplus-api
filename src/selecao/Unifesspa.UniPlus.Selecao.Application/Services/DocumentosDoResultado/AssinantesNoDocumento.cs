namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Globalization;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Escreve quem assina o documento do resultado e o local e a data dele. São os mesmos em todos os arquivos: os nomes gravados no pedido e o
/// dia do pedido no fuso da instituição.
/// </summary>
internal static class AssinantesNoDocumento
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    internal static AssinantesDoDocumento Do(string localEData, AssinantesDaEmissao assinantes) =>
        new(localEData, [.. assinantes.Aptos.Select(static apto => apto.Nome)]);

    /// <returns>O município e o dia do pedido no fuso da instituição, ou a falha quando o fuso não é reconhecido neste ambiente.</returns>
    internal static Result<string> LocalEData(LocalidadeRegente municipio, DateTimeOffset pedidoEm, IResolvedorFusoInstitucional fuso)
    {
        Result<DateOnly> dia = fuso.DiaCivilDe(pedidoEm);
        return dia.IsSuccess
            ? Result<string>.Success(LocalEData(municipio, dia.Value))
            : Result<string>.Failure(dia.Error!);
    }

    internal static string LocalEData(LocalidadeRegente municipio, DateOnly dia)
    {
        string numeroDoDia = dia.Day == 1 ? "1º" : dia.Day.ToString(Portugues);
        return $"{municipio.Nome}/{municipio.Uf}, {numeroDoDia} de {dia.ToString("MMMM' de 'yyyy", Portugues)}";
    }
}

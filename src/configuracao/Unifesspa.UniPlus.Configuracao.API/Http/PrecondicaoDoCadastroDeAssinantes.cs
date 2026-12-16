namespace Unifesspa.UniPlus.Configuracao.API.Http;

using System.Globalization;

using Microsoft.Extensions.Primitives;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O <c>If-Match</c> das escritas do cadastro de assinantes (ADR-0193): uma única revisão forte no formato <c>"n"</c>, com
/// <c>n</c> inteiro. Cabeçalho ausente não é erro de formato: a comparação e a recusa <c>428</c> são do comando. Marca
/// fraca, lista, curinga e valor que não seja inteiro são recusados como <c>400</c>.
/// </summary>
internal static class PrecondicaoDoCadastroDeAssinantes
{
    /// <summary>
    /// A revisão esperada (nula quando o cabeçalho está ausente) ou a recusa de formato. Recebe o cabeçalho bruto da
    /// requisição: o vínculo de parâmetro do MVC separa o valor por vírgula e descarta os elementos vazios, o que faria
    /// <c>"1",</c> passar por <c>"1"</c>. Os valores são juntados por vírgula, e qualquer vírgula recusa o formato.
    /// </summary>
    public static Result<int?> Ler(StringValues cabecalho)
    {
        if (cabecalho.Count == 0)
        {
            return Result<int?>.Success(null);
        }

        return !TemElementoVazio(cabecalho) && TentarLerRevisao(cabecalho.ToString().Trim(), out int revisao)
            ? Result<int?>.Success(revisao)
            : Result<int?>.Failure(RecusasDoCadastroDeAssinantes.PrecondicaoMalformada);
    }

    /// <summary>O valor do <c>ETag</c> da revisão, na mesma forma que o <c>If-Match</c> aceita.</summary>
    public static string Selo(int revisao) => $"\"{revisao.ToString(CultureInfo.InvariantCulture)}\"";

    // StringValues.ToString() pula os elementos vazios ao juntar; por isso eles são recusados antes.
    private static bool TemElementoVazio(StringValues cabecalho) => cabecalho.Any(string.IsNullOrWhiteSpace);

    // O cabeçalho inteiro é uma única marca forte, entre aspas, só de dígitos: lista, elemento vazio, W/ e * não casam.
    private static bool TentarLerRevisao(string valor, out int revisao)
    {
        revisao = 0;
        return valor.Length > 2
            && valor[0] == '"'
            && valor[^1] == '"'
            && int.TryParse(valor.AsSpan(1, valor.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out revisao);
    }
}

namespace Unifesspa.UniPlus.Configuracao.API.Http;

using System.Globalization;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O <c>If-Match</c> das escritas do cadastro de assinantes (ADR-0193): uma única revisão forte no formato <c>"n"</c>, com
/// <c>n</c> inteiro. Cabeçalho ausente não é erro de formato: a comparação e a recusa <c>428</c> são do comando. Marca
/// fraca, lista, curinga e valor que não seja inteiro são recusados como <c>400</c>.
/// </summary>
internal static class PrecondicaoDoCadastroDeAssinantes
{
    /// <summary>A revisão esperada (nula quando o cabeçalho está ausente) ou a recusa de formato.</summary>
    public static Result<int?> Ler(string? ifMatch) =>
        ifMatch is null
            ? Result<int?>.Success(null)
            : TentarLerRevisao(ifMatch.Trim(), out int revisao)
                ? Result<int?>.Success(revisao)
                : Result<int?>.Failure(RecusasDoCadastroDeAssinantes.PrecondicaoMalformada);

    /// <summary>O valor do <c>ETag</c> da revisão, na mesma forma que o <c>If-Match</c> aceita.</summary>
    public static string Selo(int revisao) => $"\"{revisao.ToString(CultureInfo.InvariantCulture)}\"";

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

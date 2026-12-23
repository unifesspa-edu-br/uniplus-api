namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Um texto do parecer na forma em que é medido, comparado e gravado: sem espaço nas pontas e em NFC. Aceita quebra de linha e
/// tabulação e recusa os outros caracteres invisíveis.
/// </summary>
public sealed record TextoDoParecer
{
    /// <summary>O máximo de caracteres do texto do documento não aceito e do texto do aceite.</summary>
    public const int ComprimentoMaximo = 2_000;

    /// <summary>O máximo de caracteres de cada item do edital citado.</summary>
    public const int ComprimentoMaximoDoItemDoEdital = 20;

    private TextoDoParecer(string? texto, int comprimentoMaximo, DomainError recusaDoComprimento)
    {
        string aparado = (texto ?? string.Empty).Trim();
        bool normalizavel = TextoNormalizavel.TentarNormalizar(aparado, out string normalizado);
        Valor = normalizavel ? normalizado : aparado;

        // O texto como veio: aparar antes tiraria das pontas o caractere de controle que o .NET trata como espaço.
        bool temCaractereRecusado = !normalizavel || TextoNormalizavel.TemCaractereRecusadoEmVariasLinhas(texto ?? string.Empty);
        Recusas =
        [
            .. RecusarSe(Valor.Length > comprimentoMaximo, recusaDoComprimento),
            .. RecusarSe(temCaractereRecusado, ParecerDaBancaErrors.CaractereNaoAceito()),
        ];
    }

    public string Valor { get; }

    /// <summary>Se veio algum texto. O que só traz caractere recusado veio, e é recusado por isso, não como texto ausente.</summary>
    public bool Informado => Valor.Length > 0 || Recusas.Count > 0;

    /// <summary>O que impede gravar o texto; vazia quando ele serve ou quando não foi informado.</summary>
    public IReadOnlyList<DomainError> Recusas { get; }

    /// <summary>A explicação de um documento não aceito ou a justificativa do aceite.</summary>
    public static TextoDoParecer DaExplicacao(string? texto) => new(texto, ComprimentoMaximo, ParecerDaBancaErrors.TextoAcimaDoLimite());

    /// <summary>O número de um item do edital que o documento descumpre.</summary>
    public static TextoDoParecer DoItemDoEdital(string? texto) =>
        new(texto, ComprimentoMaximoDoItemDoEdital, ParecerDaBancaErrors.ItemDoEditalAcimaDoLimite());

    public override string ToString() => nameof(TextoDoParecer);

    private static IEnumerable<DomainError> RecusarSe(bool descumprido, DomainError recusa) => descumprido ? [recusa] : [];
}

namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>O formulário do PDF, que existe só para listar os campos das assinaturas.</summary>
/// <param name="Dados">O dicionário como está escrito, com as referências.</param>
/// <param name="Campos">As referências dos campos, na ordem das assinaturas.</param>
public sealed partial record FormularioDasAssinaturas(ValorDoPdf.Dicionario Dados, ValorDoPdf.Lista Campos)
{
    private const int MaiorTextoPadraoEmBytes = 64;

    private static readonly FrozenSet<string> Chaves = FrozenSet.Create("Fields", "SigFlags", "DA", "DR");
    private static readonly FrozenSet<string> ChavesDaFonte = FrozenSet.Create("Type", "Subtype", "BaseFont", "Name", "Encoding");
    private static readonly FrozenSet<string> Fontes = FrozenSet.Create("Helvetica", "ZapfDingbats");
    private static readonly FrozenSet<string> Codificacoes = FrozenSet.Create(
        "StandardEncoding", "MacRomanEncoding", "WinAnsiEncoding", "PDFDocEncoding", "MacExpertEncoding");

    private static readonly ValorDoPdf.Numero Indicador = new(3);
    private static readonly ValorDoPdf.Dicionario Fonte = ValorDoPdf.Dicionario.De("<</Type/Font/Subtype/Type1>>"u8);

    /// <summary>O do PDF gerado, que ainda não tem formulário.</summary>
    public static FormularioDasAssinaturas SemAssinaturas { get; } =
        new(ValorDoPdf.Dicionario.De("<<>>"u8), new ValorDoPdf.Lista([]));

    internal ValorDoPdf UltimoCampo => Campos.Itens[^1];

    private (ValorDoPdf? Texto, ValorDoPdf? Recursos) TextoPadrao => (Dados["DA"], Dados["DR"]);

    /// <summary>
    /// Diz se a única diferença é o último campo, acrescentado aos anteriores. O texto padrão e as fontes dele podem entrar uma
    /// vez, sempre juntos, e depois não mudam. O indicador de que há assinaturas pode continuar no objeto em que a revisão
    /// anterior o gravou.
    /// </summary>
    /// <param name="anterior">O formulário como estava antes da revisão.</param>
    /// <param name="montado">Os valores deste formulário, com os objetos novos no lugar das referências.</param>
    internal bool SoAcrescentaUmCampo(FormularioDasAssinaturas anterior, ValorDoPdf.Dicionario montado) =>
        Dados.Valores.Keys.All(Chaves.Contains)
        && (montado["SigFlags"] == Indicador || (anterior.Dados["SigFlags"] is { } conferido && conferido == Dados["SigFlags"]))
        && Campos.Itens.Count > 0
        && Campos == anterior.Campos.Com(UltimoCampo)
        && (TextoPadrao == anterior.TextoPadrao
            || (anterior.TextoPadrao is (null, null) && TextoPadraoEPermitido(montado["DA"], montado["DR"])));

    private static bool TextoPadraoEPermitido(ValorDoPdf? textoPadrao, ValorDoPdf? recursos) =>
        textoPadrao is ValorDoPdf.Texto { Bytes.Length: <= MaiorTextoPadraoEmBytes } texto
        && recursos is ValorDoPdf.Dicionario { Valores.Count: 1 } unico
        && unico["Font"] is ValorDoPdf.Dicionario fontes
        && fontes.Valores.Values.All(EFontePermitida)
        && fontes.Valores.Values.Select(NomeDaFonte).Distinct().Count() == fontes.Valores.Count
        && FormaDoTextoPadrao().Match(Encoding.Latin1.GetString(texto.Bytes.Span)) is { Success: true } partes
        && fontes.Valores.ContainsKey(partes.Groups["fonte"].Value);

    /// <summary>Só fontes que todo programa de leitura já tem, sem nada que mude o desenho das letras.</summary>
    private static bool EFontePermitida(ValorDoPdf valor) =>
        valor is ValorDoPdf.Dicionario fonte
        && fonte.Valores.Keys.All(ChavesDaFonte.Contains)
        && fonte.TemOsValoresDe(Fonte)
        && Fontes.Contains(NomeDaFonte(fonte) ?? string.Empty)
        && fonte["Name"] is null or ValorDoPdf.Nome
        && (fonte["Encoding"] is null || (fonte["Encoding"] is ValorDoPdf.Nome codificacao && Codificacoes.Contains(codificacao.Valor)));

    private static string? NomeDaFonte(ValorDoPdf fonte) => ((fonte as ValorDoPdf.Dicionario)?["BaseFont"] as ValorDoPdf.Nome)?.Valor;

    /// <summary>O nome da fonte, o tamanho e, se houver, a cor em cinza ou em vermelho, verde e azul.</summary>
    [GeneratedRegex(
        @"\A/(?<fonte>[A-Za-z0-9]+) +[0-9]*\.?[0-9]+ +Tf(( +[0-9]*\.?[0-9]+) +g|( +[0-9]*\.?[0-9]+){3} +rg)? *\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex FormaDoTextoPadrao();
}

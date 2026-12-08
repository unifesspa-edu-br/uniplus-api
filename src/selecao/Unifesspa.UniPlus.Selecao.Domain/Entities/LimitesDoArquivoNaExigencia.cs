namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Errors;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;

using ValueObjects;

internal static class LimitesDoArquivoNaExigencia
{
    internal static FormatoPermitidoEntry? EntradaDoFormato(DocumentoExigido exigencia, FormatoPermitido formato) =>
        exigencia.FormatosPermitidos.Qualquer
            ? null
            : exigencia.FormatosPermitidos.Lista!.FirstOrDefault(e => e.Formato == formato);

    // O limite da exigência só vale para um formato que ela aceita: com o formato recusado, o limite de qualquer formato seria
    // inventado (cairia no padrão de 10 MB) e a mensagem de tamanho sairia errada. Ficam só o arquivo vazio e o teto do sistema.
    internal static IEnumerable<FieldError> RecusasDoTamanhoDoPedido(
        DocumentoExigido exigencia, FormatoPermitido? formato, FormatoPermitidoEntry? entrada, long tamanhoDeclaradoBytes) =>
        FormatoAceito(exigencia, formato, entrada)
            ? RecusasDoTamanho(tamanhoDeclaradoBytes, LimiteEfetivo(exigencia, entrada))
            : RecusasDoTamanhoSemExigencia(tamanhoDeclaradoBytes);

    private static bool FormatoAceito(DocumentoExigido exigencia, FormatoPermitido? formato, FormatoPermitidoEntry? entrada) =>
        formato is not null && (exigencia.FormatosPermitidos.Qualquer || entrada is not null);

    internal static IEnumerable<FieldError> RecusasDoFormato(
        DocumentoExigido exigencia, FormatoPermitido? formato, FormatoPermitidoEntry? entrada)
    {
        if (!FormatoAceito(exigencia, formato, entrada))
            yield return RecusaDoFormato();
    }

    private static FieldError RecusaDoFormato() => new("tipoDeMidia", new DomainError(
        DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia,
        "O formato do arquivo não é aceito por esta exigência. Envie um PDF, JPEG ou PNG que ela admita."));

    /// <summary>
    /// A recusa do tipo de mídia que nenhuma exigência aceita (só PDF, JPEG e PNG valem), conferida sem a exigência:
    /// quem confere um pedido em que a exigência falta ou não foi achada a obtém sem criar o arquivo.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDoTipoDeMidiaNuncaAceito(string? tipoDeMidia) =>
        ArquivoDaApresentacao.FormatoDoTipoDeMidia(tipoDeMidia) is null ? [RecusaDoFormato()] : [];

    /// <summary>
    /// As recusas do tamanho declarado que independem da exigência: vazio ou negativo, e acima do teto absoluto do sistema.
    /// Tamanho ausente não é recusado aqui.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDoTamanhoSemExigencia(long? tamanhoDeclaradoBytes) =>
        tamanhoDeclaradoBytes switch
        {
            <= 0 => [new FieldError("tamanhoBytes", ArquivoDaApresentacao.ArquivoVazio)],
            > LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes => [new FieldError("tamanhoBytes", new DomainError(
                DocumentoDaInscricaoErrorCodes.TamanhoExcedido,
                $"O arquivo excede o tamanho máximo de {MensagensDaVerificacaoDoArquivo.TamanhoFormatado(LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes)} que o sistema aceita."))],
            _ => [],
        };

    private static IEnumerable<FieldError> RecusasDoTamanho(long tamanhoDeclaradoBytes, long limite)
    {
        if (tamanhoDeclaradoBytes <= 0)
            yield return new FieldError("tamanhoBytes", ArquivoDaApresentacao.ArquivoVazio);
        else if (tamanhoDeclaradoBytes > limite)
            yield return new FieldError("tamanhoBytes", ArquivoDaApresentacao.TamanhoExcedidoAte(limite));
    }

    /// <summary>Os formatos que a exigência aceita; "qualquer" são os três que o sistema recebe.</summary>
    public static IReadOnlyList<FormatoPermitido> FormatosAceitosPor(DocumentoExigido exigencia)
    {
        ArgumentNullException.ThrowIfNull(exigencia);
        return exigencia.FormatosPermitidos.Qualquer
            ? [FormatoPermitido.Pdf, FormatoPermitido.Jpeg, FormatoPermitido.Png]
            : [.. exigencia.FormatosPermitidos.Lista!.Select(static e => e.Formato)];
    }

    /// <summary>
    /// O tamanho máximo que o portal pode anunciar para a exigência sem saber o formato: o menor limite
    /// efetivo entre os formatos aceitos. O servidor confere o do formato escolhido.
    /// </summary>
    public static long LimiteAnunciadoDe(DocumentoExigido exigencia)
    {
        ArgumentNullException.ThrowIfNull(exigencia);
        return FormatosAceitosPor(exigencia).Min(formato => LimiteEfetivo(
            exigencia, exigencia.FormatosPermitidos.Lista?.FirstOrDefault(e => e.Formato == formato)));
    }

    /// <summary>O limite da exigência (o menor entre o do formato e o global), nunca acima de 20 MB; o teto do sistema só quando ela não define nenhum.</summary>
    internal static long LimiteEfetivo(DocumentoExigido exigencia, FormatoPermitidoEntry? entrada)
    {
        long? daExigencia = (exigencia.TamanhoMaximoBytes, entrada?.TamanhoMaximoBytesMax) switch
        {
            (int global, int porFormato) => Math.Min(global, porFormato),
            (int global, null) => global,
            (null, int porFormato) => porFormato,
            _ => null,
        };
        return Math.Min(daExigencia ?? ArquivoDaApresentacao.TetoDoSistemaBytes, LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes);
    }

}

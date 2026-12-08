namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ArquivoDeclaradoNaExigencia(FormatosPermitidos? Formatos, int? TamanhoMaximoBytes);

public sealed class RequisitosDoDocumento
{
    private RequisitosDoDocumento() { }

    public RequisitosDoDocumento(FormatosPermitidos formatosPermitidos, int? tamanhoMaximoBytes,
        PrazoDeEmissao? prazoDeEmissao, ValidadeDoDocumento? validade)
    {
        ArgumentNullException.ThrowIfNull(formatosPermitidos);
        FormatosPermitidos = formatosPermitidos;
        TamanhoMaximoBytes = tamanhoMaximoBytes;
        PrazoDeEmissao = prazoDeEmissao;
        Validade = validade;
    }

    public FormatosPermitidos FormatosPermitidos { get; private set; } = null!;
    public int? TamanhoMaximoBytes { get; private set; }
    public PrazoDeEmissao? PrazoDeEmissao { get; private set; }
    public ValidadeDoDocumento? Validade { get; private set; }
    public bool FormatosHerdados { get; init; }
    public bool TamanhoHerdado { get; init; }

    public static Result<RequisitosDoDocumento> Declarar(ArquivoDeclaradoNaExigencia arquivo, PadraoDeArquivoDoTipo padrao,
        PrazoDeEmissao? prazo, ValidadeDoDocumento? validade)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(padrao);
        Result<FormatosPermitidos> formatos = arquivo.Formatos is { } declarados
            ? Result<FormatosPermitidos>.Success(declarados) : FormatosDoTipo(padrao);
        FieldError[] recusas = [.. formatos.Errors.Select(erro => erro.NoCaminhoDoItem("formatosPermitidos")), .. RecusasDoTamanhoDoTipo(arquivo.TamanhoMaximoBytes, padrao)];
        return recusas.Length > 0 ? Result<RequisitosDoDocumento>.ValidationFailure(recusas)
            : Result<RequisitosDoDocumento>.Success(new(formatos.Value!, arquivo.TamanhoMaximoBytes ?? padrao.TamanhoMaximoParaExigencia, prazo, validade)
            { FormatosHerdados = arquivo.Formatos is null, TamanhoHerdado = arquivo.TamanhoMaximoBytes is null });
    }

    public static IReadOnlyList<FieldError> RecusasDoTamanhoDoTipo(int? declarado, PadraoDeArquivoDoTipo padrao)
    {
        ArgumentNullException.ThrowIfNull(padrao);
        return declarado is null ? ValidarTamanho(padrao.TamanhoMaximoBytes) : [];
    }

    internal static int? TamanhoDeclarado(bool tamanhoHerdado, int? tamanhoMaximoBytes) =>
        tamanhoHerdado ? null : tamanhoMaximoBytes;

    internal IReadOnlyList<FieldError> RecusasDoTamanhoHerdadoDoTipo(PadraoDeArquivoDoTipo padrao) =>
        RecusasDoTamanhoDoTipo(TamanhoDeclarado(TamanhoHerdado, TamanhoMaximoBytes), padrao);

    public static IReadOnlyList<FieldError> RecusasDoTamanhoQuandoOsFormatosForamRecusados(
        bool formatosRecusados, int? declarado, PadraoDeArquivoDoTipo? padrao) =>
        formatosRecusados && padrao is not null ? RecusasDoTamanhoDoTipo(declarado, padrao) : [];

    public static IReadOnlyList<FieldError> RecusasDosFormatosDoTipo(PadraoDeArquivoDoTipo padrao)
    {
        ArgumentNullException.ThrowIfNull(padrao);
        return [.. padrao.FormatosForaDaSelecao.Select(static formato => new FieldError(null, new DomainError(
            FormatosDoDocumentoErrorCodes.FormatoDoTipoForaDoEnvio, $"O tipo de documento aceita {formato}, formato que o envio da inscrição não recebe. Informe os formatos da exigência ou ajuste o tipo de documento.")))];
    }

    private static Result<FormatosPermitidos> FormatosDoTipo(PadraoDeArquivoDoTipo padrao) =>
        RecusasDosFormatosDoTipo(padrao) is { Count: > 0 } recusas
            ? Result<FormatosPermitidos>.ValidationFailure(recusas)
            : FormatosPermitidos.Criar(false, ListaDeFormatosDoTipo(padrao));

    private static (string Formato, int? TamanhoMaximoBytesMax)[] ListaDeFormatosDoTipo(PadraoDeArquivoDoTipo padrao) =>
        [.. padrao.Formatos.Select(static formato => (formato, (int?)null))];

    internal FormatosPermitidos FormatosAoCongelar(PadraoDeArquivoDoTipo padrao)
    {
        if (!FormatosHerdados || padrao.Formatos.Count == 0) return FormatosPermitidos;
        return FormatosPermitidos.CriarLista(ListaDeFormatosDoTipo(padrao)).Value!;
    }

    internal void AplicarPadrao(FormatosPermitidos formatos, int? tamanhoMaximoBytes)
    {
        FormatosPermitidos = formatos;
        if (TamanhoHerdado && tamanhoMaximoBytes is { } tamanho)
        {
            TamanhoMaximoBytes = tamanho;
        }
    }

    public static IReadOnlyList<FieldError> ValidarTamanho(long? tamanhoMaximoBytes) =>
        tamanhoMaximoBytes is <= 0
            ? [new("tamanhoMaximoBytes", new DomainError(
                FormatosDoDocumentoErrorCodes.TamanhoMaximoBytesInvalido,
                "O tamanho máximo em bytes, quando presente, deve ser maior que zero."))]
            : tamanhoMaximoBytes is { } valor && LimiteDoTamanhoDoArquivo.Recusa(valor) is { } mensagem
                ? [new("tamanhoMaximoBytes", new DomainError(FormatosDoDocumentoErrorCodes.TamanhoMaximoBytesInvalido, mensagem))]
                : [];
}

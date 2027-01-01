namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Como um arquivo de um anexo do resultado se apresenta: o título do documento e o nome com que é baixado.</summary>
public sealed record IdentificacaoDoArquivoDoAnexo
{
    private IdentificacaoDoArquivoDoAnexo(string titulo, string nomeDoArquivo) => (Titulo, NomeDoArquivo) = (titulo, nomeDoArquivo);

    /// <summary>O anexo e a parte vêm primeiro, porque são o que distingue um documento do outro.</summary>
    public string Titulo { get; }

    /// <summary>Leva o identificador, e não o nome do processo, que pode ser longo e ter caractere que nome de arquivo não aceita.</summary>
    public string NomeDoArquivo { get; }

    public static IdentificacaoDoArquivoDoAnexo Da(ArquivoDoAnexo<LinhaDaClassificacao> arquivo, ResultadoNoDocumento resultado)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return DoPdf(TextosDosAnexosDoResultado.TituloDaClassificacao, TextosDosAnexosDoResultado.Classificacao, arquivo.Numero, arquivo.Total, resultado);
    }

    public static IdentificacaoDoArquivoDoAnexo Da(ArquivoDoAnexo<LinhaDaListaDeEspera> arquivo, ResultadoNoDocumento resultado)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return DoPdf(TextosDosAnexosDoResultado.TituloDaListaDeEspera, TextosDosAnexosDoResultado.ListaDeEspera, arquivo.Numero, arquivo.Total, resultado);
    }

    internal static IdentificacaoDoArquivoDoAnexo Da(ArquivoDoAnexo<LinhaDaListaDaChamada> arquivo, ResultadoNoDocumento resultado)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return DoPdf(TextosDosAnexosDoResultado.TituloDaHabilitacao, TextosDosAnexosDoResultado.TituloDaHabilitacao, arquivo.Numero, arquivo.Total, resultado);
    }

    public static IdentificacaoDoArquivoDoAnexo DaPlanilhaDaHabilitacao(ResultadoNoDocumento resultado) =>
        Montar(TextosDosAnexosDoResultado.TituloDaHabilitacao, TextosDosAnexosDoResultado.TituloDaHabilitacao, FormatoDeDocumento.Ods, resultado);

    /// <summary>A planilha traz o anexo inteiro num arquivo só, sem número de parte.</summary>
    public static IdentificacaoDoArquivoDoAnexo DaPlanilhaDaClassificacao(ResultadoNoDocumento resultado) =>
        Montar(TextosDosAnexosDoResultado.TituloDaClassificacao, TextosDosAnexosDoResultado.Classificacao, FormatoDeDocumento.Ods, resultado);

    /// <inheritdoc cref="DaPlanilhaDaClassificacao"/>
    public static IdentificacaoDoArquivoDoAnexo DaPlanilhaDaListaDeEspera(ResultadoNoDocumento resultado) =>
        Montar(TextosDosAnexosDoResultado.TituloDaListaDeEspera, TextosDosAnexosDoResultado.ListaDeEspera, FormatoDeDocumento.Ods, resultado);

    /// <summary>O texto com o número da parte, ou só o texto quando há uma parte única.</summary>
    internal static string ComAParte(string texto, int numero, int total) => total > 1 ? $"{texto} – parte {numero} de {total}" : texto;

    private static IdentificacaoDoArquivoDoAnexo DoPdf(string titulo, string anexo, int numero, int total, ResultadoNoDocumento resultado) =>
        Montar(ComAParte(titulo, numero, total), ComAParte(anexo, numero, total), FormatoDeDocumento.Pdf, resultado);

    private static IdentificacaoDoArquivoDoAnexo Montar(string titulo, string anexo, FormatoDeDocumento formato, ResultadoNoDocumento resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        string papel = TextosDosAnexosDoResultado.DoPapel(resultado.Papel);
        string extensao = FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(formato));
        return new(
            $"{titulo} – {resultado.NomeDoItem} ({papel}) – {resultado.NomeDoProcesso}",
            $"{resultado.IdentificadorDoProcesso} – Resultado {papel} – {anexo}.{extensao}");
    }
}

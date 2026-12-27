namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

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
        ArgumentNullException.ThrowIfNull(resultado);
        return Da(TextosDosAnexosDoResultado.TituloDaClassificacao, TextosDosAnexosDoResultado.Classificacao, arquivo.Numero, arquivo.Total, resultado);
    }

    public static IdentificacaoDoArquivoDoAnexo Da(ArquivoDoAnexo<LinhaDaListaDeEspera> arquivo, ResultadoNoDocumento resultado)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(resultado);
        return Da(TextosDosAnexosDoResultado.TituloDaListaDeEspera, TextosDosAnexosDoResultado.ListaDeEspera, arquivo.Numero, arquivo.Total, resultado);
    }

    /// <summary>O texto com o número da parte, ou só o texto quando há uma parte única.</summary>
    internal static string ComAParte(string texto, int numero, int total) => total > 1 ? $"{texto} – parte {numero} de {total}" : texto;

    private static IdentificacaoDoArquivoDoAnexo Da(string titulo, string anexo, int numero, int total, ResultadoNoDocumento resultado)
    {
        string papel = TextosDosAnexosDoResultado.DoPapel(resultado.Papel);
        return new(
            $"{ComAParte(titulo, numero, total)} – {resultado.NomeDoItem} ({papel}) – {resultado.NomeDoProcesso}",
            $"{resultado.IdentificadorDoProcesso} – Resultado {papel} – {ComAParte(anexo, numero, total)}.pdf");
    }
}

namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using System.Text;

using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.CrossReference;
using UglyToad.PdfPig.Tokens;

using Unifesspa.UniPlus.Verificador.Pdf;

using static Unifesspa.UniPlus.Verificador.Pdf.LeitorDeValoresDoPdf;

/// <summary>
/// O catálogo e as páginas do PDF que o sistema gerou, na mesma representação das revisões, para serem comparados com elas.
/// </summary>
public sealed class DocumentoGerado
{
    private readonly Dictionary<int, ValorDoPdf> _objetos = [];
    private readonly List<int> _paginas = [];

    private DocumentoGerado(Structure estrutura)
    {
        Estado = LerEstado(estrutura);
        ValorDoPdf.Dicionario catalogo = GuardarDicionario(estrutura, Estado.Trailer.Root);
        Exigir(!catalogo.Valores.ContainsKey("AcroForm"));
        LerPaginas(estrutura, catalogo.Obrigatorio<ValorDoPdf.Referencia>("Pages"));
    }

    /// <summary>De onde a primeira revisão precisa partir.</summary>
    public EstadoDePartida Estado { get; }

    /// <summary>Pelo número: o catálogo, a árvore de páginas e as listas de anotações que estão em objeto separado.</summary>
    public IReadOnlyDictionary<int, ValorDoPdf> Objetos => _objetos.AsReadOnly();

    /// <summary>O número do objeto de cada página, na ordem do documento.</summary>
    public IReadOnlyList<int> Paginas => _paginas.AsReadOnly();

    /// <exception cref="InvalidOperationException">
    /// Quando o PDF não pode ser lido sem perda, já tem formulário ou não tem o identificador com dois textos. É defeito da
    /// geração, e não do arquivo enviado. Só o tipo da falha é informado: a mensagem original pode repetir trecho do documento.
    /// </exception>
    public static DocumentoGerado Ler(ReadOnlyMemory<byte> pdf)
    {
        string tipoDaFalha;
        try
        {
            return Abrir(pdf);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            tipoDaFalha = ex.GetType().Name;
        }

        throw new InvalidOperationException($"O PDF gerado pelo sistema não tem a forma prevista ({tipoDaFalha}).");
    }

    private static DocumentoGerado Abrir(ReadOnlyMemory<byte> pdf)
    {
        using PdfDocument documento = PdfDocument.Open(pdf.ToArray(), new ParsingOptions { UseLenientParsing = false });
        ExigirPosicaoDaTabela(pdf, documento.Structure.XrefOffset);

        return new DocumentoGerado(documento.Structure);
    }

    /// <remarks>A PdfPig encontra a tabela ainda que o fim do arquivo aponte para outro lugar.</remarks>
    private static void ExigirPosicaoDaTabela(ReadOnlyMemory<byte> pdf, long posicao)
    {
        LeitorDeValoresDoPdf fim = new(pdf, pdf.Span.LastIndexOf("startxref"u8));
        fim.ExigirPalavra("startxref"u8);
        Exigir(fim.LerInteiro() == posicao);
    }

    private static EstadoDePartida LerEstado(Structure estrutura)
    {
        TrailerDictionary trailer = estrutura.Trailer;
        ValorDoPdf.Texto[] id = [.. trailer.Identifier.Select(Converter).OfType<ValorDoPdf.Texto>()];
        Exigir(id.Length == 2);

        return new EstadoDePartida(
            checked((int)estrutura.XrefOffset),
            new DadosDoTrailer(
                trailer.Size, Converter(trailer.Root), trailer.Info is { } info ? (ValorDoPdf.Referencia)Converter(info) : null, id[0]));
    }

    private void LerPaginas(Structure estrutura, ValorDoPdf.Referencia referencia)
    {
        Exigir(!_objetos.ContainsKey(referencia.NumeroDoObjeto));
        ValorDoPdf.Dicionario dados = GuardarDicionario(estrutura, referencia);
        if (dados.Obrigatorio<ValorDoPdf.Nome>("Type").Valor == "Page")
        {
            _paginas.Add(referencia.NumeroDoObjeto);
            GuardarAnotacoes(estrutura, dados);
            return;
        }

        foreach (ValorDoPdf filho in dados.Obrigatorio<ValorDoPdf.Lista>("Kids").Itens)
        {
            LerPaginas(estrutura, (ValorDoPdf.Referencia)filho);
        }
    }

    private void GuardarAnotacoes(Structure estrutura, ValorDoPdf.Dicionario pagina)
    {
        if (pagina.Valores.GetValueOrDefault("Annots") is ValorDoPdf.Referencia anotacoes)
        {
            Exigir(_objetos.TryAdd(anotacoes.NumeroDoObjeto, LerObjeto(estrutura, anotacoes)));
        }
    }

    private ValorDoPdf.Dicionario GuardarDicionario(Structure estrutura, ValorDoPdf.Referencia referencia)
    {
        ValorDoPdf.Dicionario dados = (ValorDoPdf.Dicionario)LerObjeto(estrutura, referencia);
        _objetos[referencia.NumeroDoObjeto] = dados;

        return dados;
    }

    private static ValorDoPdf LerObjeto(Structure estrutura, ValorDoPdf.Referencia referencia) =>
        Converter(estrutura.GetObject(new IndirectReference(referencia.NumeroDoObjeto, referencia.Geracao)).Data);

    private static ValorDoPdf Converter(IToken lido) => lido switch
    {
        ArrayToken lista => new ValorDoPdf.Lista([.. lista.Data.Select(Converter)]),
        DictionaryToken dados => new ValorDoPdf.Dicionario(
            dados.Data.ToDictionary(static par => ConverterNome(par.Key), static par => Converter(par.Value), StringComparer.Ordinal)),
        _ => ConverterSimples(lido),
    };

    private static ValorDoPdf ConverterSimples(IToken lido) => lido switch
    {
        NullToken => new ValorDoPdf.Nulo(),
        BooleanToken booleano => new ValorDoPdf.Booleano(booleano.Data),
        NumericToken numero => new ValorDoPdf.Numero((decimal)numero.Data) { EscritoSemPonto = !numero.HasDecimalPlaces },
        NameToken nome => new ValorDoPdf.Nome(ConverterNome(nome.Data)),
        IndirectReferenceToken referencia => Converter(referencia.Data),
        HexToken texto => new ValorDoPdf.Texto(texto.Memory),
        StringToken texto => new ValorDoPdf.Texto(ConverterTexto(texto.GetBytes())),
        _ => throw new FormatException("O PDF gerado tem um valor de tipo não previsto."),
    };

    private static ValorDoPdf.Referencia Converter(IndirectReference referencia) =>
        new(checked((int)referencia.ObjectNumber), referencia.Generation);

    /// <remarks>Fora do ASCII, a PdfPig entrega o mesmo nome para escritas diferentes, e não dá para saber qual foi usada.</remarks>
    private static string ConverterNome(string nome)
    {
        Exigir(Ascii.IsValid(nome));
        return nome;
    }

    /// <remarks>
    /// A quebra de linha escrita dentro do texto vale um avanço de linha, mas a PdfPig a entrega como está, e não dá para
    /// distingui-la do retorno de carro que faz parte do texto.
    /// </remarks>
    private static byte[] ConverterTexto(byte[] texto)
    {
        Exigir(!texto.Contains((byte)'\r'));
        return texto;
    }
}

namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Xml;

/// <summary>
/// A autoria dentro da planilha do Excel: autores dos comentários, pessoas dos comentários em discussão, quem alterou a
/// pasta compartilhada, quem atualizou a tabela dinâmica, quem fez os cenários e as exibições pessoais e a pasta em que o
/// arquivo estava.
/// </summary>
/// <param name="prefixos">Os nomes no começo dos comentários da parte; nulo quando ela não é de comentários.</param>
internal sealed class RegraDoExcel(PrefixosDosComentarios? prefixos) : RegraDeAutoria
{
    private const string ComentariosEmDiscussao = "http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments";

    private static readonly NomeXml PastaDoArquivo = new("http://schemas.microsoft.com/office/spreadsheetml/2010/11/ac", "absPath");

    // O que fica em cada atributo: nulo onde o formato dispensa o atributo.
    private static readonly FrozenDictionary<(string Elemento, string Atributo), string?> AtributosDaPlanilha =
        new Dictionary<(string, string), string?>
        {
            [("fileSharing", "userName")] = null,
            [("pivotCacheDefinition", "refreshedBy")] = null,
            [("scenario", "user")] = null,
            [("scenario", "comment")] = null,
            [("header", "userName")] = AutorSemNome,
            [("rcmt", "author")] = AutorSemNome,
            [("userInfo", "name")] = AutorSemNome,
        }.ToFrozenDictionary();

    private static readonly FrozenDictionary<(string Elemento, string Atributo), string?> AtributosDasPessoas =
        new Dictionary<(string, string), string?>
        {
            [("person", "displayName")] = AutorSemNome,
            [("person", "userId")] = AutorSemNome,
            [("person", "providerId")] = "None",
        }.ToFrozenDictionary();

    private static readonly FrozenSet<string> CaminhosDeConexao = ["odcFile", "sourceFile"];

    // O Excel dá a cada exibição o nome de quem a criou, e o nome não pode se repetir: os blocos saem inteiros.
    private static readonly FrozenSet<string> ExibicoesPessoais = ["customWorkbookViews", "customSheetViews"];

    private NomeXml _elemento;

    public static bool Serve(NomeXml raiz) => raiz.Espaco == ComentariosEmDiscussao || EspacosDoOffice.DoExcel.Contains(raiz.Espaco);

    public override TratamentoDoElemento Tratar(XmlReader elemento)
    {
        _elemento = NomeXml.De(elemento);
        if (_elemento == PastaDoArquivo || (EDaPlanilha && ExibicoesPessoais.Contains(_elemento.Local)))
        {
            return TratamentoDoElemento.Retirar;
        }

        return prefixos is not null && EDaPlanilha ? TratarComentario(prefixos) : TratamentoDoElemento.Copiar;
    }

    public override string? Atributo(XmlReader atributo)
    {
        if (EDaPlanilha && CaminhosDeConexao.Contains(atributo.LocalName))
        {
            VinculoComArquivo.Recusar(atributo.Value);
        }

        return AtributosDoElemento.TryGetValue((_elemento.Local, atributo.LocalName), out string? semNome) && !string.IsNullOrWhiteSpace(atributo.Value)
            ? semNome
            : atributo.Value;
    }

    public override string Texto(string atual) =>
        _elemento.Local == PrefixosDosComentarios.Autor
            ? PrefixosDosComentarios.SemNomeDoAutor(atual)
            : prefixos?.Trocar(atual) ?? atual;

    private bool EDaPlanilha => EspacosDoOffice.DoExcel.Contains(_elemento.Espaco);

    private FrozenDictionary<(string Elemento, string Atributo), string?> AtributosDoElemento =>
        EDaPlanilha ? AtributosDaPlanilha
        : _elemento.Espaco == ComentariosEmDiscussao ? AtributosDasPessoas
        : FrozenDictionary<(string, string), string?>.Empty;

    private TratamentoDoElemento TratarComentario(PrefixosDosComentarios comentarios)
    {
        if (_elemento.Local == PrefixosDosComentarios.Comentario)
        {
            comentarios.IrParaOProximo();
        }

        return _elemento.Local is PrefixosDosComentarios.Autor or PrefixosDosComentarios.Trecho
            ? TratamentoDoElemento.TratarTexto
            : TratamentoDoElemento.Copiar;
    }
}

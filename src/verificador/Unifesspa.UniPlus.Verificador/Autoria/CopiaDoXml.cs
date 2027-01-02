namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Text;
using System.Xml;

/// <summary>Copia um XML em fluxo, aplicando a regra de autoria, sem carregar a parte inteira na memória.</summary>
internal sealed class CopiaDoXml : IDisposable
{
    private const string DeclaracaoDePrefixo = "http://www.w3.org/2000/xmlns/";

    // As quebras de linha escritas como código do caractere são conteúdo e continuam escritas assim.
    private static readonly XmlWriterSettings Escrita =
        new() { Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), NewLineHandling = NewLineHandling.Entitize };

    private readonly XmlReader _leitor;
    private readonly XmlWriter _escritor;
    private readonly RegraDeAutoria _regra;
    private readonly char[] _bloco = new char[4096];
    private bool _alterou;

    private CopiaDoXml(XmlReader leitor, Stream destino, RegraDeAutoria regra)
    {
        _leitor = leitor;
        _escritor = XmlWriter.Create(destino, Escrita);
        _regra = regra;
    }

    /// <returns>Se a regra mudou algo na cópia.</returns>
    public static bool Copiar(XmlReader leitor, Stream destino, RegraDeAutoria regra, CancellationToken cancellationToken)
    {
        using CopiaDoXml copia = new(leitor, destino, regra);
        leitor.Read();
        while (!leitor.EOF)
        {
            cancellationToken.ThrowIfCancellationRequested();
            copia.CopiarNo();
        }

        return copia._alterou;
    }

    public void Dispose() => _escritor.Dispose();

    private void CopiarNo()
    {
        if (_leitor.NodeType == XmlNodeType.Element)
        {
            CopiarElemento();
            return;
        }

        CopiarNoSemElemento();
        _leitor.Read();
    }

    private void CopiarNoSemElemento()
    {
        switch (_leitor.NodeType)
        {
            case XmlNodeType.Text or XmlNodeType.CDATA:
            case XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when _leitor.Depth > 0:
                CopiarTexto();
                break;
            case XmlNodeType.EndElement:
                _escritor.WriteFullEndElement();
                break;
            default:
                CopiarNoAuxiliar();
                break;
        }
    }

    private void CopiarNoAuxiliar()
    {
        switch (_leitor.NodeType)
        {
            case XmlNodeType.XmlDeclaration:
                CopiarDeclaracao();
                break;
            case XmlNodeType.Comment:
                _escritor.WriteComment(_leitor.Value);
                break;
            case XmlNodeType.ProcessingInstruction:
                _escritor.WriteProcessingInstruction(_leitor.Name, _leitor.Value);
                break;
        }
    }

    private void CopiarDeclaracao()
    {
        if (_leitor.GetAttribute("standalone") == "yes")
        {
            _escritor.WriteStartDocument(standalone: true);
        }
    }

    private void CopiarTexto()
    {
        int lidos;
        while ((lidos = _leitor.ReadValueChunk(_bloco, 0, _bloco.Length)) > 0)
        {
            _escritor.WriteChars(_bloco, 0, lidos);
        }
    }

    private void CopiarElemento()
    {
        TratamentoDoElemento tratamento = _regra.Tratar(_leitor);
        if (tratamento == TratamentoDoElemento.Retirar)
        {
            _leitor.Skip();
            _alterou = true;
            return;
        }

        CopiarAbertura();
        CopiarInterior(tratamento);
    }

    private void CopiarAbertura()
    {
        _escritor.WriteStartElement(_leitor.Prefix, _leitor.LocalName, _leitor.NamespaceURI);
        while (_leitor.MoveToNextAttribute())
        {
            CopiarAtributo(_leitor.Value);
        }

        _leitor.MoveToElement();
    }

    private void CopiarInterior(TratamentoDoElemento tratamento)
    {
        if (_leitor.IsEmptyElement)
        {
            _escritor.WriteEndElement();
            _leitor.Read();
        }
        else if (tratamento == TratamentoDoElemento.TratarTexto)
        {
            CopiarTextoTratado();
        }
        else
        {
            _leitor.Read();
        }
    }

    private void CopiarTextoTratado()
    {
        string atual = _leitor.ReadElementContentAsString();
        string tratado = _regra.Texto(atual);
        _alterou |= tratado != atual;
        _escritor.WriteString(tratado);
        _escritor.WriteFullEndElement();
    }

    private void CopiarAtributo(string atual)
    {
        string? tratado = _leitor.NamespaceURI == DeclaracaoDePrefixo ? atual : _regra.Atributo(_leitor);
        _alterou |= tratado != atual;
        if (tratado is not null)
        {
            _escritor.WriteAttributeString(_leitor.Prefix, _leitor.LocalName, _leitor.NamespaceURI, tratado);
        }
    }
}

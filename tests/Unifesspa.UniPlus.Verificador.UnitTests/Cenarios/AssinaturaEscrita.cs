namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Globalization;
using System.Text.RegularExpressions;

using AwesomeAssertions;

/// <summary>
/// Os objetos novos de uma assinatura, com a forma medida em arquivos do assinador do gov.br, e o que o teste muda neles. Nos
/// textos, <c>@nome</c> é a referência ao objeto que tem esse nome.
/// </summary>
internal sealed partial class AssinaturaEscrita
{
    /// <summary>O lugar dos três últimos números do <c>ByteRange</c>, preenchidos depois de a revisão ser escrita.</summary>
    public const string LugarDoTrecho = "0000000001 0000000002 0000000003";

    private readonly List<(string Nome, string Valor)> _objetos;
    private readonly List<(string De, string Para)> _trocas = [];

    public AssinaturaEscrita(int ordem)
    {
        Bloco = $"3082{ordem:X4}{new string('0', 56)}";
        _objetos =
        [
            ("campo", $"<</FT/Sig/Type/Annot/Subtype/Widget/F 132/T(Assinatura {ordem})/V @assinatura/P @pagina/Rect[10 20.5 175 65.5]/AP<</N @desenho>>>>"),
            ("assinatura", $"<</Type/Sig/Filter/Adobe.PPKLite/SubFilter/adbe.pkcs7.detached/M(D:20261223)/Contents<{Bloco}>/ByteRange[0 {LugarDoTrecho}]>>"),
            ("desenho", "<</Length 8/Type/XObject/Subtype/Form/Resources<</XObject<</Im1 @imagem>>>>/FormType 1/BBox[0.0 0.0 165.0 45.0]>>stream\n/Im1 Do\n\nendstream"),
            ("imagem", "<</Length 3/Type/XObject/Subtype/Image/Filter/FlateDecode/BitsPerComponent 8/Width 440/Height 120/ColorSpace/DeviceRGB/DecodeParms @parametros>>stream\nRGB\nendstream"),
            ("parametros", "<</BitsPerComponent 8/Predictor 15/Columns 440/Colors 3>>"),
        ];
    }

    /// <summary>Os algarismos do conteúdo assinado.</summary>
    public string Bloco { get; }

    /// <summary>A posição da página no documento, a partir de 1.</summary>
    public int Pagina { get; private set; } = 1;

    public bool TemFontes { get; private set; }

    /// <summary>O que muda na revisão depois de os objetos da assinatura serem gravados.</summary>
    public Action<RevisaoEscritaBuilder> MudancaDaRevisao { get; private set; } = static _ => { };

    /// <summary>As chaves cujo valor passa a ficar em objeto separado: AcroForm, Fields, SigFlags ou Annots.</summary>
    public string[] Separadas { get; private set; } = [];

    /// <summary>Recebe os três números corretos do trecho assinado e devolve os que são escritos.</summary>
    public Func<(int Ate, int Desde, int Tamanho), (int Ate, int Desde, int Tamanho)> Trecho { get; private set; } = static trecho => trecho;

    public AssinaturaEscrita NaPagina(int pagina)
    {
        Pagina = pagina;
        return this;
    }

    public AssinaturaEscrita Separando(params string[] chaves)
    {
        Separadas = chaves;
        return this;
    }

    /// <summary>Acrescenta ao formulário o texto padrão e as duas fontes, em objetos separados.</summary>
    public AssinaturaEscrita ComFontes()
    {
        TemFontes = true;
        return ComObjeto("recursos", "<</Font @fontes>>")
            .ComObjeto("fontes", "<</Helv @helvetica/ZaDb @zapf>>")
            .ComObjeto("helvetica", "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Name/Helv/Encoding/WinAnsiEncoding>>")
            .ComObjeto("zapf", "<</Type/Font/Subtype/Type1/BaseFont/ZapfDingbats/Name/ZaDb>>");
    }

    /// <summary>Declara que o documento só admite novas assinaturas.</summary>
    public AssinaturaEscrita ComRestricao() => Trocar(
        "/M(",
        "/Reference[<</Type/SigRef/TransformMethod/DocMDP/TransformParams<</Type/TransformParams/P 2/V/1.2>>>>]/M(");

    public AssinaturaEscrita ComObjeto(string nome, string valor)
    {
        _objetos.Add((nome, valor));
        return this;
    }

    public AssinaturaEscrita SemObjeto(string nome)
    {
        _objetos.RemoveAll(objeto => objeto.Nome == nome);
        return this;
    }

    /// <summary>Troca um texto que aparece uma só vez nos objetos da revisão, novos ou gravados de novo.</summary>
    public AssinaturaEscrita Trocar(string de, string para)
    {
        _trocas.Add((de, para));
        return this;
    }

    public AssinaturaEscrita ComTrecho(Func<(int Ate, int Desde, int Tamanho), (int Ate, int Desde, int Tamanho)> mudanca)
    {
        Trecho = mudanca;
        return this;
    }

    public AssinaturaEscrita NaRevisao(Action<RevisaoEscritaBuilder> mudanca)
    {
        MudancaDaRevisao = mudanca;
        return this;
    }

    /// <summary>O número de cada objeto novo, na ordem em que são gravados.</summary>
    public Dictionary<string, int> Numerar(int primeiro) =>
        _objetos.Select((objeto, ordem) => (objeto.Nome, Numero: primeiro + ordem)).ToDictionary(o => o.Nome, o => o.Numero);

    /// <summary>Todos os objetos da revisão, com as trocas do teste e os números no lugar dos nomes.</summary>
    public IEnumerable<(int Numero, string Valor)> Escrever(IEnumerable<(int Numero, string Valor)> existentes, Dictionary<string, int> numeros)
    {
        List<(int Numero, string Valor)> objetos = [.. existentes, .. _objetos.Select(objeto => (numeros[objeto.Nome], objeto.Valor))];
        foreach ((string de, string para) in _trocas)
        {
            int[] encontrados = [.. Enumerable.Range(0, objetos.Count).Where(i => objetos[i].Valor.Split(de).Length == 2)];
            encontrados.Should().ContainSingle($"o teste troca «{de}» em um objeto só");
            (int numero, string valor) = objetos[encontrados[0]];
            objetos[encontrados[0]] = (numero, valor.Replace(de, para, StringComparison.Ordinal));
        }

        return objetos.Select(objeto => (objeto.Numero, Nome().Replace(
            objeto.Valor, nome => string.Create(CultureInfo.InvariantCulture, $" {numeros[nome.Groups["nome"].Value]} 0 R"))));
    }

    [GeneratedRegex("@(?<nome>[a-z]+)")]
    private static partial Regex Nome();
}

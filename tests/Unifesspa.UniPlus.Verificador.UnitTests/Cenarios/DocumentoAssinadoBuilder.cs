namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Globalization;
using System.Text;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>Um PDF gerado e as assinaturas acrescentadas a ele, cada uma em uma revisão que parte da anterior.</summary>
internal sealed class DocumentoAssinadoBuilder
{
    private readonly DocumentoGerado _gerado;
    private readonly PdfAssinadoBuilder _pdf;
    private readonly string _catalogo;
    private readonly List<string> _campos = [];
    private readonly Dictionary<int, List<string>> _anotacoes = [];

    // Os objetos separados que guardam o valor de uma chave: AcroForm, Fields, SigFlags e, em cada página, Annots.
    private readonly Dictionary<string, int> _separados = [];

    // Como está escrito cada objeto existente; só é gravado de novo o que muda.
    private readonly Dictionary<int, string> _existentes = [];
    private string _fontes = string.Empty;

    public DocumentoAssinadoBuilder(byte[]? gerado = null)
    {
        byte[] pdf = gerado ?? new PdfGeradoBuilder().Build();
        _gerado = DocumentoGerado.Ler(pdf);
        _pdf = new PdfAssinadoBuilder(pdf, _gerado.Estado);
        _catalogo = EscreverSem("AcroForm", _gerado.Objetos[Catalogo]);
        foreach (int pagina in _gerado.Paginas)
        {
            GuardarAnotacoes(pagina, ((ValorDoPdf.Dicionario)_gerado.Objetos[pagina])["Annots"]);
        }
    }

    public int Tamanho => _pdf.Tamanho;

    private int Catalogo => _gerado.Estado.Trailer.Root.NumeroDoObjeto;

    public static DocumentoAssinadoBuilder SobreOPdfDoSistema() => new(File.ReadAllBytes("Fixtures/pdf-gerado.pdf"));

    public DocumentoAssinadoBuilder ComAssinatura(Action<AssinaturaEscrita>? diferencas = null)
    {
        AssinaturaEscrita assinatura = new(_campos.Count + 1);
        diferencas?.Invoke(assinatura);
        int inicio = _pdf.Tamanho;
        _pdf.ComRevisao(revisao => Gravar(revisao, assinatura), escrita => PreencherTrecho(escrita, inicio, assinatura));

        return this;
    }

    /// <summary>Acrescenta uma revisão só com os objetos que o teste indica.</summary>
    public DocumentoAssinadoBuilder ComOutraRevisao(Action<RevisaoEscritaBuilder> objetos)
    {
        _pdf.ComRevisao(revisao => objetos(revisao.SemObjetos()));
        return this;
    }

    public DocumentoAssinadoBuilder ComTextoNoFim(string texto)
    {
        _pdf.ComTextoNoFim(texto);
        return this;
    }

    public MudancasDaAssinatura Conferir(int assinaturasEsperadas = 3) =>
        MudancasDaAssinatura.Conferir(_gerado, _pdf.Ler(assinaturasEsperadas), _pdf.Tamanho);

    private void Gravar(RevisaoEscritaBuilder revisao, AssinaturaEscrita assinatura)
    {
        Array.ForEach(assinatura.Separadas, chave => assinatura.ComObjeto(NomeDoSeparado(chave), $"!{chave}"));
        int pagina = _gerado.Paginas[assinatura.Pagina - 1];
        Dictionary<string, int> numeros = new(assinatura.Numerar(revisao.PrimeiroNumeroNovo)) { ["pagina"] = pagina };
        Acrescentar(assinatura, numeros);
        IEnumerable<(int, string)> mudados = MudarExistentes(pagina).Select(static par => (par.Key, par.Value));
        revisao.SemObjetos();
        foreach ((int numero, string valor) in assinatura.Escrever(mudados, numeros).Where(static objeto => !objeto.Valor.StartsWith('!')))
        {
            revisao.ComObjeto(numero, valor);
        }

        assinatura.MudancaDaRevisao(revisao);
    }

    private void Acrescentar(AssinaturaEscrita assinatura, Dictionary<string, int> numeros)
    {
        foreach (string chave in assinatura.Separadas)
        {
            _separados[chave == "Annots" ? $"{chave}{numeros["pagina"]}" : chave] = numeros[NomeDoSeparado(chave)];
        }

        _campos.Add($"{numeros["campo"]} 0 R");
        _anotacoes[numeros["pagina"]].Add($"{numeros["campo"]} 0 R");
        _fontes = assinatura.TemFontes ? $"/DA(/Helv 0 Tf 0 g )/DR {numeros["recursos"]} 0 R" : _fontes;
    }

    private static string NomeDoSeparado(string chave) => $"separado{chave.ToLowerInvariant()}";

    /// <summary>Os objetos, fora os da própria assinatura, que passam a ser escritos de outro modo.</summary>
    private Dictionary<int, string> MudarExistentes(int pagina)
    {
        Dictionary<int, string> atuais = [];
        string campos = Colocar(atuais, "Fields", $"[{string.Join(' ', _campos)}]");
        string indicador = Colocar(atuais, "SigFlags", "3");
        string formulario = Colocar(atuais, "AcroForm", $"<</Fields {campos}/SigFlags {indicador}{_fontes}>>");
        string anotacoes = Colocar(atuais, $"Annots{pagina}", $"[{string.Join(' ', _anotacoes[pagina])}]");
        atuais[Catalogo] = $"{_catalogo}/AcroForm {formulario}>>";
        atuais[pagina] = $"{EscreverSem("Annots", _gerado.Objetos[pagina])}/Annots {anotacoes}>>";
        Dictionary<int, string> mudados = atuais.Where(par => _existentes.GetValueOrDefault(par.Key) != par.Value).ToDictionary();
        foreach ((int numero, string escrito) in mudados)
        {
            _existentes[numero] = escrito;
        }

        return mudados;
    }

    private string Colocar(Dictionary<int, string> objetos, string chave, string valor)
    {
        if (!_separados.TryGetValue(chave, out int numero))
        {
            return valor;
        }

        objetos[numero] = valor;
        return $"{numero} 0 R";
    }

    private void GuardarAnotacoes(int pagina, ValorDoPdf? anotacoes)
    {
        ValorDoPdf? lista = anotacoes;
        if (anotacoes is ValorDoPdf.Referencia separadas)
        {
            _separados[$"Annots{pagina}"] = separadas.NumeroDoObjeto;
            lista = _gerado.Objetos[separadas.NumeroDoObjeto];
        }

        _anotacoes[pagina] = [.. (lista as ValorDoPdf.Lista)?.Itens.Select(static item => Escrever(item).Trim()) ?? []];
        _existentes[pagina] = $"{EscreverSem("Annots", _gerado.Objetos[pagina])}/Annots {(anotacoes is null ? null : Escrever(anotacoes).Trim())}>>";
    }

    private static string PreencherTrecho(string escrita, int inicio, AssinaturaEscrita assinatura)
    {
        int doBloco = inicio + escrita.IndexOf($"<{assinatura.Bloco}>", StringComparison.Ordinal);
        int depois = doBloco + assinatura.Bloco.Length + 2;
        (int ate, int desde, int tamanho) = assinatura.Trecho((doBloco, depois, inicio + escrita.Length - depois));

        return escrita.Replace(AssinaturaEscrita.LugarDoTrecho, $"{ate:D10} {desde:D10} {tamanho:D10}", StringComparison.Ordinal);
    }

    private static string EscreverSem(string chave, ValorDoPdf valor) => Escrever(((ValorDoPdf.Dicionario)valor).Sem(chave))[..^2];

    private static string Escrever(ValorDoPdf valor) => valor switch
    {
        ValorDoPdf.Referencia referencia => $" {referencia.NumeroDoObjeto} {referencia.Geracao} R",
        ValorDoPdf.Nome nome => $"/{nome.Valor}",
        ValorDoPdf.Numero numero => string.Create(CultureInfo.InvariantCulture, $" {numero.Valor}"),
        ValorDoPdf.Booleano booleano => booleano.Valor ? " true" : " false",
        ValorDoPdf.Texto texto => $"({Encoding.Latin1.GetString(texto.Bytes.Span)})",
        ValorDoPdf.Lista lista => $"[{string.Concat(lista.Itens.Select(Escrever))}]",
        ValorDoPdf.Dicionario dados => $"<<{string.Concat(dados.Valores.Select(static par => $"/{par.Key}{Escrever(par.Value)}"))}>>",
        _ => throw new NotSupportedException(valor.GetType().Name),
    };
}

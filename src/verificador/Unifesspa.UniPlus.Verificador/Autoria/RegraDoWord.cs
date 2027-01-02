namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Text.RegularExpressions;
using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>
/// A autoria dentro do documento do Word: comentários, alterações registradas, permissões de edição, reações, tarefas e o
/// caminho do modelo. Serve a toda parte que não tem regra própria, porque a busca é pelo espaço de nomes.
/// </summary>
internal sealed partial class RegraDoWord : RegraDeAutoria
{
    private const string Provedor = "userProvider";
    private const string SemProvedor = "None";

    // Os comentários modernos guardam a conta de quem reagiu ou recebeu uma tarefa.
    private static readonly FrozenSet<string> EspacosComContas =
    [
        "http://schemas.microsoft.com/office/comments/2020/reactions",
        "http://schemas.microsoft.com/office/tasks/2019/documenttasks",
    ];

    // Os identificadores com que o Word liga um controle de conteúdo às propriedades básicas e às estendidas.
    private static readonly FrozenSet<string> PropriedadesDoDocumento = FrozenSet.ToFrozenSet(
        ["{6C3C8BC8-F283-45AE-878A-BAB7291924A1}", "{6668398D-A668-4E3E-A5EB-62B293D839F1}"],
        StringComparer.OrdinalIgnoreCase);

    private readonly CamposDoWord _campos = new();
    private bool _temConta;

    public override TratamentoDoElemento Tratar(XmlReader elemento)
    {
        _temConta = EspacosComContas.Contains(elemento.NamespaceURI);
        if (elemento.LocalName == "dataBinding")
        {
            ConferirControleLigado(elemento);
        }

        return EspacosDoOffice.DoWord.Contains(elemento.NamespaceURI) ? TratarElementoDoWord(elemento) : TratamentoDoElemento.Copiar;
    }

    public override string? Atributo(XmlReader atributo) =>
        atributo.LocalName switch
        {
            "author" when EspacosDoOffice.DoWord.Contains(atributo.NamespaceURI) => SemNome(atributo.Value),
            "initials" or "ed" when EspacosDoOffice.DoWord.Contains(atributo.NamespaceURI) => null,
            "userName" or "userId" when _temConta => SemNome(atributo.Value),
            Provedor when _temConta => SemProvedor,
            _ => atributo.Value,
        };

    public override string Texto(string atual)
    {
        _campos.Acrescentar(atual);
        return atual;
    }

    private static string AtributoDe(XmlReader elemento, string nome) =>
        EspacosDoOffice.DoWord.Append(elemento.NamespaceURI)
            .Select(espaco => elemento.GetAttribute(nome, espaco))
            .FirstOrDefault(static valor => valor is not null) ?? string.Empty;

    private static void ConferirControleLigado(XmlReader controle)
    {
        bool mostraRetirada = PropriedadesDoDocumento.Contains(AtributoDe(controle, "storeItemID"))
            && !RegraDasPropriedades.FicaEntreAsBasicas(UltimoPasso().Match(AtributoDe(controle, "xpath")).Groups["nome"].Value);

        Exigir(!mostraRetirada && !PropriedadesDoSharePoint.Cita(AtributoDe(controle, "prefixMappings")), CampoQueMostraAutoria);
    }

    private TratamentoDoElemento TratarElementoDoWord(XmlReader elemento)
    {
        ConferirCampo(elemento);
        return elemento.LocalName switch
        {
            "attachedTemplate" => TratamentoDoElemento.Retirar,
            "instrText" or "delInstrText" => TratamentoDoElemento.TratarTexto,
            _ => TratamentoDoElemento.Copiar,
        };
    }

    private void ConferirCampo(XmlReader elemento)
    {
        if (elemento.LocalName == "fldChar")
        {
            _campos.Marcar(AtributoDe(elemento, "fldCharType"));
        }
        else if (elemento.LocalName == "fldSimple")
        {
            CamposDoWord.Conferir(AtributoDe(elemento, "instr"));
        }
    }

    // "/ns1:coreProperties[1]/ns0:title[1]" termina em "title".
    [GeneratedRegex(@"(?<nome>\w+)(\[\d+\])?\s*$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex UltimoPasso();
}

namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Xml;

/// <summary>Retira de uma parte <c>.rels</c> as relações que apontariam para o que saiu do pacote.</summary>
/// <param name="retiradas">Os identificadores das relações que saem.</param>
internal sealed class RegraDasRelacoes(IReadOnlySet<string> retiradas) : RegraDeAutoria
{
    public override TratamentoDoElemento Tratar(XmlReader elemento) =>
        NomeXml.De(elemento) == RelacoesDoOffice.Relacao && retiradas.Contains(elemento.GetAttribute("Id") ?? string.Empty)
            ? TratamentoDoElemento.Retirar
            : TratamentoDoElemento.Copiar;
}

/// <summary>Retira de <c>[Content_Types].xml</c> o tipo das partes que saíram do pacote.</summary>
internal sealed class RegraDosTipos(IReadOnlySet<string> partesRetiradas) : RegraDeAutoria
{
    public override TratamentoDoElemento Tratar(XmlReader elemento) =>
        NomeXml.De(elemento) == TiposDasPartesDoOffice.TipoDeUmaParte && partesRetiradas.Contains(TiposDasPartesDoOffice.NomeDaParte(elemento))
            ? TratamentoDoElemento.Retirar
            : TratamentoDoElemento.Copiar;
}

/// <summary>
/// Deixa nas propriedades do documento só uma lista permitida: o que um programa acrescentar fora dela sai, mesmo que não
/// seja conhecido aqui.
/// </summary>
internal sealed class RegraDasPropriedades : RegraDeAutoria
{
    private const string PropriedadesBasicas = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
    private const string DublinCore = "http://purl.org/dc/elements/1.1/";
    private const string DatasDoDublinCore = "http://purl.org/dc/terms/";

    // O programa e a versão ficam porque quem abre o arquivo decide por eles como compor a página.
    private static readonly string[] Estatisticas =
    [
        "TotalTime", "Pages", "Words", "Characters", "CharactersWithSpaces", "Lines", "Paragraphs",
        "Application", "AppVersion", "DocSecurity", "ScaleCrop", "LinksUpToDate", "SharedDoc", "HyperlinksChanged",
    ];

    private static readonly NomeXml[] Basicas =
    [
        new(DublinCore, "title"), new(DublinCore, "subject"), new(DublinCore, "language"),
        new(DatasDoDublinCore, "created"), new(DatasDoDublinCore, "modified"),
        new(PropriedadesBasicas, "lastPrinted"), new(PropriedadesBasicas, "revision"),
    ];

    private static readonly FrozenSet<NomeXml> Raizes =
        EspacosDoOffice.DePropriedadesEstendidas.Select(static espaco => new NomeXml(espaco, "Properties"))
            .Append(new NomeXml(PropriedadesBasicas, "coreProperties"))
            .ToFrozenSet();

    private static readonly FrozenSet<NomeXml> Permitidas =
        EspacosDoOffice.DePropriedadesEstendidas.SelectMany(static espaco => Estatisticas.Select(nome => new NomeXml(espaco, nome)))
            .Concat(Basicas)
            .ToFrozenSet();

    public static bool Serve(NomeXml raiz) => Raizes.Contains(raiz);

    public static bool FicaEntreAsBasicas(string nome) => Basicas.Any(basica => basica.Local == nome);

    public override TratamentoDoElemento Tratar(XmlReader elemento) =>
        elemento.Depth == 0 || Permitidas.Contains(NomeXml.De(elemento)) ? TratamentoDoElemento.Copiar : TratamentoDoElemento.Retirar;
}

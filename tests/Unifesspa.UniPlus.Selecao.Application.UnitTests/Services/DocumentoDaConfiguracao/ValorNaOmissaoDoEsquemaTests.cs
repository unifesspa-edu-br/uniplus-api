namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

/// <summary>
/// O valor que o esquema anuncia em <c>x-valorNaOmissao</c> é o que a publicação grava quando o campo falta: o registro do documento
/// que o omite é igual ao do documento que o escreve, e muda com qualquer outro valor.
/// </summary>
public sealed partial class ValorNaOmissaoDoEsquemaTests
{
    private const string Anotacao = "x-valorNaOmissao";
    private const string OutraDivulgacao = """{"camposPublicos":["NUMERO_INSCRICAO","NOME_ABREVIADO"],"justificativa":"Motivo"}""";

    private static readonly string PastaDoEsquema = Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "v1");

    /// <summary>O campo no esquema, um lugar dele na configuração completa e um valor diferente do anunciado.</summary>
    public static TheoryData<string, string, string> Casos => new()
    {
        { "bancas/suplentes", "/cronograma/fases/3/bancasRequeridas/0/regraDeDeliberacao/suplentes", "1" },
        { "comuns/admiteInstanciaSuperior", "/cronograma/fases/3/regraRecurso/admiteInstanciaSuperior", "true" },
        { "comuns/guardaDaVaga", "/cronograma/fases/3/regraRecurso/guardaDaVaga", "\"NAO_GUARDA\"" },
        { "cronograma/noMesmoMomentoDaAnterior", "/cronograma/fases/2/noMesmoMomentoDaAnterior", "true" },
        { "documento/indicaCursoDaListaDeEspera", "/opcoesDeCurso/indicaCursoDaListaDeEspera", "true" },
        { "documento/divulgacao", "/divulgacao", OutraDivulgacao },
        { "exigencias/qualquer", "/documentosExigidos/exigencias/0/formatosPermitidos/qualquer", "true" },
        { "item-do-formulario/pedirConfirmacao", "/formularios/0/itens/0/pedirConfirmacao", "true" },
        { "regras-de-comprovacao/quantidadeMinima", "/documentosExigidos/regrasDeComprovacao/0/quantidadeMinima", "2" },
        { "regras-de-comprovacao/quantidadeMinima", "/documentosExigidos/regrasDeComprovacao/2/quantidadeMinima", "2" },
        { "restricao-de-valor/anos", "/formularios/0/itens/6/restricoes/0/dataMaxima/anos", "10" },
        { "restricao-de-valor/dias", "/formularios/0/itens/6/restricoes/0/dataMaxima/dias", "5" },
    };

    [Theory(DisplayName = "O campo omitido é publicado com o valor que o esquema anuncia")]
    [MemberData(nameof(Casos))]
    public void Publicar_CampoOmitido_GravaOValorAnunciado(string campo, string ponteiro, string outroValor)
    {
        ArgumentNullException.ThrowIfNull(ponteiro);
        string anunciado = Anotados().Single(anotado => anotado.Campo == campo).Declaracao[Anotacao]!.ToJsonString();

        string omitido = Registro(ponteiro, null);

        omitido.Should().Be(Registro(ponteiro, anunciado));
        omitido.Should().NotBe(Registro(ponteiro, outroValor));
    }

    [Fact(DisplayName = "Todo campo anotado no esquema tem caso que o publica sem o valor")]
    public void Esquema_CampoAnotado_TemCaso() =>
        Anotados().Select(static anotado => anotado.Campo).Should()
            .BeEquivalentTo(Casos.Select(static caso => (string)caso[0]).Distinct(StringComparer.Ordinal));

    [Fact(DisplayName = "Campo obrigatório não anuncia valor para a omissão")]
    public void Esquema_CampoObrigatorio_NaoEAnotado() =>
        Declaracoes().Where(static declarado => declarado.Obrigatorio && declarado.Declaracao.ContainsKey(Anotacao))
            .Select(static declarado => declarado.Campo).Should().BeEmpty();

    [Fact(DisplayName = "Onde o esquema declara default, o valor na omissão é o mesmo")]
    public void Esquema_CampoComDefault_AnunciaOMesmoValor() =>
        Declaracoes().Where(static declarado => declarado.Declaracao.ContainsKey("default")).Should().NotBeEmpty()
            .And.OnlyContain(static declarado => JsonNode.DeepEquals(declarado.Declaracao["default"], declarado.Declaracao[Anotacao]));

    [Fact(DisplayName = "A descrição do campo anotado diz o que vale na omissão")]
    public void Esquema_CampoAnotado_DescreveAOmissao() =>
        Anotados().Where(static anotado => !Descricao(anotado.Declaracao).Contains("Ausente equivale a ", StringComparison.Ordinal))
            .Select(static anotado => anotado.Campo).Should().BeEmpty();

    private static string Registro(string ponteiro, string? valor)
    {
        JsonObject documento = PublicacaoDoDocumentoDeTeste.Completo();
        int corte = ponteiro.LastIndexOf('/');
        JsonObject dono = PonteiroJson.Resolver(documento, ponteiro[..corte])!.AsObject();
        if (valor is null) dono.Remove(ponteiro[(corte + 1)..]);
        else dono[ponteiro[(corte + 1)..]] = JsonNode.Parse(valor);
        string registro = Identificador().Replace(PublicacaoDoDocumentoDeTeste.Publicar(documento).ConfiguracaoCongelada, "id");
        return ComListasOrdenadas(JsonNode.Parse(registro)!).ToJsonString();
    }

    // Cada publicação cria os seus identificadores, e a ordem de algumas listas do registro depende deles.
    private static JsonNode ComListasOrdenadas(JsonNode no) => no switch
    {
        JsonObject objeto => new JsonObject(objeto.Select(static propriedade =>
            KeyValuePair.Create(propriedade.Key, propriedade.Value is { } valor ? ComListasOrdenadas(valor) : null))),
        JsonArray lista => new JsonArray([.. lista.Select(static item => item is null ? null : ComListasOrdenadas(item))
            .OrderBy(static item => item?.ToJsonString(), StringComparer.Ordinal)]),
        _ => no.DeepClone(),
    };

    private static CampoDoEsquema[] Anotados() => [.. Declaracoes().Where(static declarado => declarado.Declaracao.ContainsKey(Anotacao))];

    private static IEnumerable<CampoDoEsquema> Declaracoes() =>
        from arquivo in Directory.GetFiles(PastaDoEsquema, "*.schema.json")
        from trecho in Objetos(JsonNode.Parse(File.ReadAllText(arquivo)))
        where trecho["properties"] is JsonObject
        let obrigatorios = Obrigatorios(trecho).ToHashSet(StringComparer.Ordinal)
        from propriedade in trecho["properties"]!.AsObject()
        where propriedade.Value is JsonObject
        select new CampoDoEsquema(
            $"{Path.GetFileName(arquivo).Split('.')[0]}/{propriedade.Key}", propriedade.Value.AsObject(), obrigatorios.Contains(propriedade.Key));

    // A obrigatoriedade também pode vir de um ramo condicional do mesmo objeto.
    private static IEnumerable<string> Obrigatorios(JsonObject trecho) =>
        (trecho["required"] as JsonArray ?? []).Select(static nome => nome!.GetValue<string>())
            .Concat(new[] { "allOf", "anyOf", "oneOf" }.SelectMany(palavra => trecho[palavra] as JsonArray ?? [])
                .Concat([trecho["then"], trecho["else"]]).OfType<JsonObject>().SelectMany(Obrigatorios));

    private static IEnumerable<JsonObject> Objetos(JsonNode? no) => no switch
    {
        JsonObject objeto => objeto.SelectMany(static propriedade => Objetos(propriedade.Value)).Prepend(objeto),
        JsonArray lista => lista.SelectMany(Objetos),
        _ => [],
    };

    private static string Descricao(JsonObject declaracao) =>
        (declaracao["description"] ?? JsonNode.Parse(File.ReadAllText(Path.Join(PastaDoEsquema, declaracao["$ref"]!.GetValue<string>())))!["description"])!.GetValue<string>();

    [GeneratedRegex("[0-9a-f]{8}(-?[0-9a-f]{4}){3}-?[0-9a-f]{12}")]
    private static partial Regex Identificador();

    private sealed record CampoDoEsquema(string Campo, JsonObject Declaracao, bool Obrigatorio);
}

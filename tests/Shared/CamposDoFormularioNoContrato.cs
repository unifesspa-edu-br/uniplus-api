namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json;

using AwesomeAssertions;

/// <summary>
/// O que o contrato publicado diz de cada campo dos pedidos de formulário que a Configuração e a Seleção compartilham: o
/// campo que a API recusa ausente ou nulo consta em <c>required</c> e não oferece o nulo; o que a API aceita ausente não
/// consta em <c>required</c>. As listas são declaradas uma vez por pedido e valem para os dois módulos.
/// </summary>
public static class CamposDoFormularioNoContrato
{
    private static readonly (string Pedido, string[] Campos)[] Recusados =
    [
        ("ApresentacaoDaPaginaInput", ["titulo"]),
        ("ApresentacaoDoCampoInput", ["rotulo", "tipoDeCampo"]),
        ("CondicaoPrecondicaoInput", ["operador"]),
        ("ExibicaoEObrigatoriedadeInput", ["obrigatoriedade"]),
        ("DadoColetadoInput", ["apresentacao", "regras"]),
        ("GrupoColetadoInput", ["ocorrencias", "regras"]),
        ("GrupoPortavel", ["ocorrencias", "regras", "subitens"]),
        ("ImpedimentoInput", ["mensagem", "quando"]),
        ("ItemPortavel", ["regras"]),
        ("ObrigatoriedadeInput", ["tipo"]),
        ("OcorrenciasDoGrupoInput", ["incluiCandidato", "minimo"]),
        ("OpcoesCondicionadasInput", ["valores"]),
        ("PaginaDoFormularioInput", ["apresentacao"]),
        ("PaginaPortavel", ["grupos", "itens"]),
        ("RegraDerivacaoPortavel", ["quando"]),
        ("RegrasDoCampoInput", ["obrigatoriedade"]),
        ("TermoExigidoInput", ["regras"]),
        ("TermoPortavel", ["regras"]),
    ];

    private static readonly (string Pedido, string[] Campos)[] Aceitos =
    [
        ("ApresentacaoDaPaginaInput", ["aviso", "descricao"]),
        ("ExibicaoEObrigatoriedadeInput", ["exibicao"]),
        ("ItemPortavel", ["formato", "oferta"]),
        ("OpcoesCondicionadasInput", ["quando"]),
        ("PaginaDoFormularioInput", ["bloco"]),
        ("PaginaPortavel", ["exibicao"]),
        ("RegraDerivacaoPortavel", ["contribui"]),
        ("RegrasDoCampoInput", ["exibicao"]),
    ];

    /// <summary>A identidade da ocorrência é recusada ausente; as respostas dela, não. O pedido só existe na Configuração.</summary>
    private static readonly (string Pedido, string[] Campos)[] RecusadosSoNaConfiguracao = [("OcorrenciaRecebida", ["id"])];

    private static readonly (string Pedido, string[] Campos)[] AceitosSoNaConfiguracao = [("OcorrenciaRecebida", ["respostas"])];

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

    public static TheoryData<string, string> CamposRecusadosSoNaConfiguracao => Combinar(RecusadosSoNaConfiguracao);

    public static TheoryData<string, string> CamposAceitosSoNaConfiguracao => Combinar(AceitosSoNaConfiguracao);

    public static void ConferirRecusado(JsonElement especificacao, string pedido, string campo)
    {
        JsonElement schema = SchemaDe(especificacao, pedido);

        ObrigatoriosDe(schema).Should().Contain(campo, $"{pedido} deve listar {campo} como obrigatório");
        AceitaNulo(schema.GetProperty("properties").GetProperty(campo)).Should().BeFalse($"{pedido}.{campo} não oferece o nulo");
    }

    public static void ConferirAceito(JsonElement especificacao, string pedido, string campo)
    {
        JsonElement schema = SchemaDe(especificacao, pedido);

        schema.GetProperty("properties").TryGetProperty(campo, out _).Should().BeTrue($"{pedido}.{campo} é publicado");
        ObrigatoriosDe(schema).Should().NotContain(campo, $"{pedido}.{campo} não é obrigatório");
    }

    private static TheoryData<string, string> Combinar((string Pedido, string[] Campos)[] pedidos)
    {
        TheoryData<string, string> dados = [];
        foreach ((string pedido, string[] campos) in pedidos)
        {
            foreach (string campo in campos)
            {
                dados.Add(pedido, campo);
            }
        }

        return dados;
    }

    private static JsonElement SchemaDe(JsonElement especificacao, string pedido) =>
        especificacao.GetProperty("components").GetProperty("schemas").GetProperty(pedido);

    private static IEnumerable<string?> ObrigatoriosDe(JsonElement schema) =>
        schema.TryGetProperty("required", out JsonElement obrigatorios)
            ? obrigatorios.EnumerateArray().Select(static campo => campo.GetString())
            : [];

    private static bool AceitaNulo(JsonElement campo) =>
        TipoNulo(campo)
        || Alternativas(campo, "oneOf").Concat(Alternativas(campo, "anyOf")).Any(AceitaNulo);

    private static bool TipoNulo(JsonElement campo)
    {
        if (!campo.TryGetProperty("type", out JsonElement tipo))
        {
            return false;
        }

        return tipo.ValueKind == JsonValueKind.Array
            ? tipo.EnumerateArray().Any(static item => item.GetString() == "null")
            : tipo.GetString() == "null";
    }

    private static JsonElement[] Alternativas(JsonElement campo, string palavra) =>
        campo.TryGetProperty(palavra, out JsonElement alternativas) ? [.. alternativas.EnumerateArray()] : [];
}

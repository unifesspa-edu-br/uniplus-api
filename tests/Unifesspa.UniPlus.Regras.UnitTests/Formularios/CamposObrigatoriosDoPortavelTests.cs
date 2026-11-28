namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O formulário que chega de fora, lido do corpo JSON: o campo obrigatório ausente ou nulo é recusado no próprio campo, com o
/// código que o cobre, e junto das demais recusas do documento; nunca chega à conversão.
/// </summary>
public sealed class CamposObrigatoriosDoPortavelTests
{
    private const string Item = """
        {
          "fatoCodigo": "RENDA",
          "regras": {
            "obrigatoriedade": { "tipo": "NUNCA" },
            "restricoes": [{ "tipo": "OPCOES_PERMITIDAS", "entradas": [{ "valores": ["A"] }] }]
          }
        }
        """;

    private const string Subitem = """{ "fatoCodigo": "NOME", "regras": { "obrigatoriedade": { "tipo": "NUNCA" } } }""";

    private const string Grupo = $$"""
        {
          "codigo": "FAMILIA",
          "ocorrencias": { "minimo": 0, "incluiCandidato": false },
          "regras": { "obrigatoriedade": { "tipo": "NUNCA" } },
          "subitens": [{{Subitem}}]
        }
        """;

    private const string Formulario = $$"""
        {
          "paginas": [{ "codigo": "DADOS", "itens": [{{Item}}], "grupos": [{{Grupo}}] }],
          "termos": [{ "codigo": "TERMO", "regras": { "obrigatoriedade": { "tipo": "NUNCA" } } }],
          "derivacoes": [{ "fatoCodigo": "DERIVADO", "booleano": true, "regras": [{ "quando": [] }] }],
          "agregados": []
        }
        """;

    private static readonly (string Caminho, string Codigo)[] Obrigatorios =
    [
        ("paginas[0].itens", CodigosDeValidacao.Obrigatorio),
        ("paginas[0].grupos", CodigosDeValidacao.Obrigatorio),
        ("paginas[0].itens[0].regras", CodigosDeValidacao.Obrigatorio),
        ("paginas[0].itens[0].regras.restricoes[0].entradas[0].valores", CodigosDeValidacao.Obrigatorio),
        ("paginas[0].grupos[0].ocorrencias", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].ocorrencias.minimo", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].ocorrencias.incluiCandidato", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("paginas[0].grupos[0].regras", CodigosDeValidacao.Obrigatorio),
        ("paginas[0].grupos[0].subitens", CodigosDeValidacao.Obrigatorio),
        ("termos[0].regras", CodigosDeValidacao.Obrigatorio),
        ("derivacoes[0].regras[0].quando", CodigosDeValidacao.Obrigatorio),
    ];

    public static TheoryData<string, string, bool> CamposObrigatorios
    {
        get
        {
            TheoryData<string, string, bool> dados = [];
            foreach ((string caminho, string codigo) in Obrigatorios)
            {
                dados.Add(caminho, codigo, false);
                dados.Add(caminho, codigo, true);
            }

            return dados;
        }
    }

    private static FormularioPortavel Ler(string caminho, bool nulo) =>
        nulo ? CorpoJsonDeTeste.LerComNulo<FormularioPortavel>(Formulario, caminho) : CorpoJsonDeTeste.LerSem<FormularioPortavel>(Formulario, caminho);

    [Fact(DisplayName = "O formulário completo é aceito, para a recusa dos demais testes ser só do campo que falta")]
    public void Formulario_Completo_Aceito()
    {
        Result<DefinicaoFormulario> definicao = CorpoJsonDeTeste.Ler<FormularioPortavel>(Formulario).ParaDefinicao();

        definicao.IsSuccess.Should().BeTrue(definicao.Error?.Message);
    }

    [Theory(DisplayName = "O campo obrigatório ausente ou nulo é recusado no próprio campo, com o código que o cobre")]
    [MemberData(nameof(CamposObrigatorios))]
    public void CampoObrigatorio_AusenteOuNulo_RecusadoNoCampo(string caminho, string codigo, bool nulo)
    {
        Result<DefinicaoFormulario> definicao = Ler(caminho, nulo).ParaDefinicao();

        definicao.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e => e.Field == caminho && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O campo obrigatório ausente ou nulo sai junto das demais recusas do documento")]
    [MemberData(nameof(CamposObrigatorios))]
    public void CampoObrigatorio_AusenteOuNulo_SaiJuntoDasDemaisRecusas(string caminho, string codigo, bool nulo)
    {
        FormularioPortavel formulario = Ler(caminho, nulo) with { Agregados = [null!] };

        Result<DefinicaoFormulario> definicao = formulario.ParaDefinicao();

        definicao.Errors.Should().HaveCount(2);
        definicao.Errors.Should().Contain(e => e.Field == caminho && e.Error.Code == codigo);
        definicao.Errors.Should().Contain(e => e.Field == "agregados[0]");
    }

    [Theory(DisplayName = "Dois campos obrigatórios ausentes no mesmo documento voltam em duas recusas, cada uma no seu campo")]
    [InlineData(false)]
    [InlineData(true)]
    public void DoisCamposObrigatoriosAusentes_VoltamJuntos(bool nulo)
    {
        FormularioPortavel semRegrasDoTermo = Ler("termos[0].regras", nulo);
        FormularioPortavel semOcorrencias = Ler("paginas[0].grupos[0].ocorrencias", nulo);
        FormularioPortavel formulario = semRegrasDoTermo with { Paginas = semOcorrencias.Paginas };

        Result<DefinicaoFormulario> definicao = formulario.ParaDefinicao();

        definicao.Errors.Select(static e => e.Field).Should().Equal("paginas[0].grupos[0].ocorrencias", "termos[0].regras");
    }
}

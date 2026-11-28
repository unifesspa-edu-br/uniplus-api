namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O formulário portável importado, lido do corpo JSON: o campo que o contrato publica como obrigatório continua recusado,
/// ausente ou nulo, com o código de sempre, e o campo que o contrato não exige continua aceito, ausente ou nulo, com o mesmo
/// resultado.
/// </summary>
public sealed class PortavelSemCampoTests
{
    private const string Corpo = """
        {
          "paginas": [{
            "codigo": "DADOS",
            "exibicao": null,
            "itens": [{ "fatoCodigo": "RENDA", "regras": { "obrigatoriedade": { "tipo": "SEMPRE" } }, "oferta": ["A"], "formato": null }],
            "grupos": [{
              "codigo": "FAMILIA",
              "ocorrencias": { "minimo": 0, "incluiCandidato": false, "maximo": 3 },
              "regras": { "obrigatoriedade": { "tipo": "NUNCA" } },
              "subitens": [{ "fatoCodigo": "NOME", "regras": { "obrigatoriedade": { "tipo": "SEMPRE" } } }]
            }]
          }],
          "termos": [{ "codigo": "TERMO_A", "regras": { "obrigatoriedade": { "tipo": "SEMPRE" } } }],
          "derivacoes": [
            { "fatoCodigo": "DERIVADO_SIM", "booleano": true, "regras": [{ "quando": [], "contribui": "X" }] },
            { "fatoCodigo": "DERIVADO_COD", "booleano": false, "regras": [{ "quando": [], "contribui": "X" }] }
          ],
          "agregados": []
        }
        """;

    public static TheoryData<string, string, string, bool> CamposRecusados
    {
        get
        {
            TheoryData<string, string, string, bool> dados = [];
            foreach ((string ausente, string campo, string codigo) in Recusas)
            {
                dados.Add(ausente, campo, codigo, false);
                dados.Add(ausente, campo, codigo, true);
            }

            return dados;
        }
    }

    public static TheoryData<string, bool> CamposAceitos
    {
        get
        {
            TheoryData<string, bool> dados = [];
            foreach (string ausente in Aceitos)
            {
                dados.Add(ausente, false);
                dados.Add(ausente, true);
            }

            return dados;
        }
    }

    private static (string Ausente, string Campo, string Codigo)[] Recusas =>
    [
        ("termos[0].regras.obrigatoriedade", "termos[0].regras.obrigatoriedade", FormularioPortavelErrorCodes.ObrigatoriedadeInvalida),
        ("termos[0].regras.obrigatoriedade.tipo", "termos[0].regras.obrigatoriedade", FormularioPortavelErrorCodes.ObrigatoriedadeInvalida),
        ("paginas[0].itens[0].regras.obrigatoriedade.tipo", "paginas[0].itens[0].regras.obrigatoriedade", FormularioPortavelErrorCodes.ObrigatoriedadeInvalida),
        ("paginas[0].grupos[0].regras.obrigatoriedade", "paginas[0].grupos[0].regras.obrigatoriedade", FormularioPortavelErrorCodes.ObrigatoriedadeInvalida),
        ("paginas[0].grupos[0].regras.obrigatoriedade.tipo", "paginas[0].grupos[0].regras.obrigatoriedade", FormularioPortavelErrorCodes.ObrigatoriedadeInvalida),
        ("derivacoes[1].regras[0].contribui", "derivacoes[1].regras[0].contribui", RegraDerivacaoErrorCodes.ContribuiObrigatorio),
    ];

    private static string[] Aceitos =>
    [
        "paginas[0].exibicao",
        "paginas[0].itens[0].oferta",
        "paginas[0].itens[0].formato",
        "paginas[0].grupos[0].ocorrencias.maximo",
        "derivacoes[0].regras[0].contribui",
    ];

    private static FormularioPortavel Ler(string ausente, bool nulo) =>
        nulo ? CorpoJsonDeTeste.LerComNulo<FormularioPortavel>(Corpo, ausente) : CorpoJsonDeTeste.LerSem<FormularioPortavel>(Corpo, ausente);

    [Fact(DisplayName = "O formulário portável completo é aceito")]
    public void ParaDefinicao_CorpoCompleto_EhAceito()
    {
        CorpoJsonDeTeste.Ler<FormularioPortavel>(Corpo).ParaDefinicao().IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "O formulário portável sem o campo que o contrato exige continua recusado com o código de sempre")]
    [MemberData(nameof(CamposRecusados))]
    public void ParaDefinicao_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        Result<DefinicaoFormulario> definicao = Ler(ausente, nulo).ParaDefinicao();

        definicao.Errors.Should().Contain(e => e.Field != null && e.Field.StartsWith(campo, StringComparison.Ordinal) && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O formulário portável sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(CamposAceitos))]
    public void ParaDefinicao_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        Ler(ausente, nulo).ParaDefinicao().IsSuccess.Should().BeTrue();
    }
}

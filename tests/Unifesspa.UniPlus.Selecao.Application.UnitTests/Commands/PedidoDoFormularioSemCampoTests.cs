namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

/// <summary>
/// Os pedidos de definir os itens, os grupos, as páginas e os termos do formulário do processo, lidos do corpo JSON: o campo
/// que o contrato publica como obrigatório continua recusado, ausente ou nulo, com o código e o caminho de sempre, e o campo que o
/// contrato não exige continua aceito, ausente ou nulo, com o mesmo resultado.
/// </summary>
public sealed class PedidoDoFormularioSemCampoTests
{
    private const string Condicao = """{ "dado": "BAIXA_RENDA", "operador": "IGUAL", "valor": true }""";

    private const string Item = $$"""
        {
          "dadoCodigo": "BAIXA_RENDA",
          "ordem": 0,
          "apresentacao": { "rotulo": "Baixa renda", "tipoDeCampo": "SIM_OU_NAO" },
          "regras": {
            "exibicao": null,
            "obrigatoriedade": { "tipo": "SEMPRE" },
            "impedimento": { "quando": [[{{Condicao}}]], "mensagem": "Não pode." }
          }
        }
        """;

    private const string CampoDoGrupo = """
        {
          "dadoCodigo": "DECLARA_IRPF_MEMBRO_FAMILIA",
          "ordem": 0,
          "apresentacao": { "rotulo": "Declara imposto de renda", "tipoDeCampo": "SIM_OU_NAO" },
          "regras": { "obrigatoriedade": { "tipo": "SEMPRE" } }
        }
        """;

    private const string Grupo = $$"""
        {
          "codigo": "COMPOSICAO",
          "ordem": 1,
          "rotulo": "Composição familiar",
          "ocorrencias": { "minimo": 1, "incluiCandidato": false },
          "regras": { "exibicao": null, "obrigatoriedade": { "tipo": "SEMPRE" } },
          "subitens": [{{CampoDoGrupo}}]
        }
        """;

    private const string Pagina = """
        { "codigo": "DADOS", "ordem": 1, "tipo": "SECAO", "bloco": null, "apresentacao": { "titulo": "Dados", "descricao": null, "aviso": null } }
        """;

    private const string Termo = """
        {
          "codigo": "TERMO_LGPD",
          "ordem": 0,
          "termo": { "termoId": "019a0000-0000-7000-8000-000000000001", "versaoId": "019a0000-0000-7000-8000-000000000002" },
          "regras": { "exibicao": null, "obrigatoriedade": { "tipo": "SEMPRE" } }
        }
        """;

    public static TheoryData<string, string, string, bool> ItensRecusados => Dobrar(
        ("apresentacao", "itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
        ("apresentacao", "itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoObrigatorio),
        ("apresentacao.rotulo", "itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
        ("apresentacao.tipoDeCampo", "itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoObrigatorio),
        ("regras", "itens[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "itens[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "itens[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida),
        ("regras.impedimento.quando", "itens[0].regras.impedimento.quando", ItemFormularioErrorCodes.ImpedimentoSemCondicao));

    public static TheoryData<string, bool> ItensAceitos => Dobrar("regras.exibicao");

    public static TheoryData<string, string, string, bool> GruposRecusados => Dobrar(
        ("ocorrencias", "grupos[0].ocorrencias.minimo", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias", "grupos[0].ocorrencias.incluiCandidato", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias.minimo", "grupos[0].ocorrencias.minimo", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias.incluiCandidato", "grupos[0].ocorrencias.incluiCandidato", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("regras", "grupos[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "grupos[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "grupos[0].regras.obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida));

    public static TheoryData<string, bool> GruposAceitos => Dobrar("regras.exibicao");

    public static TheoryData<string, string, string, bool> PaginasRecusadas => Dobrar(
        ("apresentacao", "paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
        ("apresentacao.titulo", "paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));

    public static TheoryData<string, bool> PaginasAceitas => Dobrar("bloco", "apresentacao.descricao", "apresentacao.aviso", "exibicao");

    public static TheoryData<string, string, string, bool> TermosRecusados => Dobrar(
        ("regras", "termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida));

    public static TheoryData<string, bool> TermosAceitos => Dobrar("regras.exibicao");

    private static TheoryData<string, string, string, bool> Dobrar(params (string Ausente, string Campo, string Codigo)[] casos)
    {
        TheoryData<string, string, string, bool> dados = [];
        foreach ((string ausente, string campo, string codigo) in casos)
        {
            dados.Add(ausente, campo, codigo, false);
            dados.Add(ausente, campo, codigo, true);
        }

        return dados;
    }

    private static TheoryData<string, bool> Dobrar(params string[] ausentes)
    {
        TheoryData<string, bool> dados = [];
        foreach (string ausente in ausentes)
        {
            dados.Add(ausente, false);
            dados.Add(ausente, true);
        }

        return dados;
    }

    private static T Ler<T>(string corpo, string ausente, bool nulo) =>
        nulo ? CorpoJsonDeTeste.LerComNulo<T>(corpo, ausente) : CorpoJsonDeTeste.LerSem<T>(corpo, ausente);

    private static ContextoDoCatalogo Contexto() => ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());

    [Theory(DisplayName = "O item sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(ItensRecusados))]
    public void Item_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([Ler<DadoColetadoInput>(Item, ausente, nulo)], Contexto());

        lidos.Erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O item sem o campo que o contrato não exige continua aceito e igual ao item com o campo nulo")]
    [MemberData(nameof(ItensAceitos))]
    public void Item_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        DadoColetadoInput item = Ler<DadoColetadoInput>(Item, ausente, nulo);

        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([item], Contexto());

        lidos.Erros.Should().BeEmpty();
        item.Should().BeEquivalentTo(Ler<DadoColetadoInput>(Item, ausente, nulo: true));
    }

    [Theory(DisplayName = "O grupo sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(GruposRecusados))]
    public void Grupo_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([Ler<GrupoColetadoInput>(Grupo, ausente, nulo)], Contexto());

        lidos.Erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O grupo sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(GruposAceitos))]
    public void Grupo_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([Ler<GrupoColetadoInput>(Grupo, ausente, nulo)], Contexto());

        lidos.Erros.Should().BeEmpty();
    }

    [Theory(DisplayName = "A página sem o campo que o contrato exige continua recusada com o código e o caminho de sempre")]
    [MemberData(nameof(PaginasRecusadas))]
    public void Pagina_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([Ler<PaginaDoFormularioInput>(Pagina, ausente, nulo)]);

        lidas.Erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "A página sem o campo que o contrato não exige continua aceita")]
    [MemberData(nameof(PaginasAceitas))]
    public void Pagina_SemCampoOpcional_ContinuaAceita(string ausente, bool nulo)
    {
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([Ler<PaginaDoFormularioInput>(Pagina, ausente, nulo)]);

        lidas.Erros.Should().BeEmpty();
        lidas.Montadas.Should().ContainSingle();
    }

    [Theory(DisplayName = "O termo sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(TermosRecusados))]
    public void Termo_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        TermosLidos lidos = EscritaDosTermos.Ler([Ler<TermoExigidoInput>(Termo, ausente, nulo)]);

        lidos.Erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O termo sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(TermosAceitos))]
    public void Termo_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        TermosLidos lidos = EscritaDosTermos.Ler([Ler<TermoExigidoInput>(Termo, ausente, nulo)]);

        lidos.Erros.Should().BeEmpty();
        lidos.Regras.Should().ContainSingle().Which.Should().NotBeNull();
    }
}

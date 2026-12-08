namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O conteúdo do modelo de formulário, lido do corpo JSON: o campo que o contrato publica como obrigatório continua recusado,
/// ausente ou nulo, com o código e o caminho de sempre, e o campo que o contrato não exige continua aceito, ausente ou nulo,
/// sem recusa. As quatro listas do conteúdo (itens, termos, pressupostos e grupos) são recusadas, ausentes ou nulas, e a lista vazia
/// declara nenhum.
/// </summary>
public sealed class ConteudoDoModeloSemCampoTests
{
    private readonly CenarioDoHandlerDoModelo _cenario = new();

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
        ("apresentacao", "itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoObrigatorio),
        ("apresentacao.tipoDeCampo", "itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoObrigatorio),
        ("regras", "itens[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "itens[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "itens[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.impedimento.quando", "itens[0].regras.impedimento.quando", ItemFormularioErrorCodes.ImpedimentoSemCondicao));

    public static TheoryData<string, bool> ItensAceitos => Dobrar("regras.exibicao");

    public static TheoryData<string, string, string, bool> GruposRecusados => Dobrar(
        ("ocorrencias", "grupos[0].ocorrencias.minimo", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias", "grupos[0].ocorrencias.incluiCandidato", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias.minimo", "grupos[0].ocorrencias.minimo", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("ocorrencias.incluiCandidato", "grupos[0].ocorrencias.incluiCandidato", GrupoFormularioErrorCodes.OcorrenciasObrigatorias),
        ("regras", "grupos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "grupos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "grupos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida));

    public static TheoryData<string, bool> GruposAceitos => Dobrar("regras.exibicao");

    public static TheoryData<string, bool> TextosDoItemRecusados => Dobrar("apresentacao", "apresentacao.rotulo");

    public static TheoryData<string, bool> TextosDaPaginaRecusados => Dobrar("apresentacao", "apresentacao.titulo");

    public static TheoryData<string, bool> PaginasAceitas => Dobrar("bloco", "apresentacao.descricao", "apresentacao.aviso", "exibicao");

    public static TheoryData<string, string, string, bool> TermosRecusados => Dobrar(
        ("regras", "termos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade", "termos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida),
        ("regras.obrigatoriedade.tipo", "termos[0].regras.obrigatoriedade", ModeloFormularioErrorCodes.ObrigatoriedadeInvalida));

    public static TheoryData<string, bool> TermosAceitos => Dobrar("regras.exibicao");

    public static TheoryData<string, bool> ListasObrigatorias => Dobrar("itens", "termos", "pressupostos", "grupos");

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

    private static IReadOnlyList<FieldError> Recusas(ConteudoDoModeloInput conteudo)
    {
        LeituraDoConteudo leitura = new(new Dictionary<string, string>(StringComparer.Ordinal));
        leitura.Ler(conteudo);
        return leitura.Recusas;
    }

    private static ConteudoDoModeloInput Conteudo(
        PaginaDoFormularioInput? pagina = null, DadoColetadoInput? item = null, TermoExigidoInput? termo = null, GrupoColetadoInput? grupo = null) =>
        new(
            pagina is null ? [] : [pagina],
            item is null ? [] : [item],
            termo is null ? [] : [termo],
            [],
            grupo is null ? [] : [grupo],
            "Modelo");

    [Theory(DisplayName = "O item do modelo sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(ItensRecusados))]
    public void Item_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        Recusas(Conteudo(item: Ler<DadoColetadoInput>(Item, ausente, nulo))).Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O item do modelo sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(ItensAceitos))]
    public void Item_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        Recusas(Conteudo(item: Ler<DadoColetadoInput>(Item, ausente, nulo))).Should().BeEmpty();
    }

    [Theory(DisplayName = "O grupo do modelo sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(GruposRecusados))]
    public void Grupo_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        Recusas(Conteudo(grupo: Ler<GrupoColetadoInput>(Grupo, ausente, nulo))).Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O grupo do modelo sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(GruposAceitos))]
    public void Grupo_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        Recusas(Conteudo(grupo: Ler<GrupoColetadoInput>(Grupo, ausente, nulo))).Should().BeEmpty();
    }

    [Theory(DisplayName = "O item do modelo sem o rótulo continua recusado, ao gravar, com o código do rótulo obrigatório")]
    [MemberData(nameof(TextosDoItemRecusados))]
    public async Task Item_SemRotulo_RecusaAoGravarComOCodigoDeSempre(string ausente, bool nulo)
    {
        DadoColetadoInput item = Ler<DadoColetadoInput>(Item.Replace("BAIXA_RENDA", "CERTIFICADO", StringComparison.Ordinal).Replace(
            "\"ordem\": 0,", "\"ordem\": 0, \"paginaCodigo\": \"DADOS\",", StringComparison.Ordinal), ausente, nulo);

        Result<Guid> resultado = await _cenario.CriarAsync(CenarioDoHandlerDoModelo.Conteudo(item));

        resultado.Errors.Should().Contain(e => e.Field == "conteudo.itens[0].apresentacao.rotulo" && e.Error.Code == ItemFormularioErrorCodes.RotuloObrigatorio);
    }

    [Theory(DisplayName = "A página do modelo sem o título continua recusada, ao gravar, com o código do título inválido")]
    [MemberData(nameof(TextosDaPaginaRecusados))]
    public async Task Pagina_SemTitulo_RecusaAoGravarComOCodigoDeSempre(string ausente, bool nulo)
    {
        PaginaDoFormularioInput pagina = Ler<PaginaDoFormularioInput>(Pagina.Replace("\"ordem\": 1", "\"ordem\": 0", StringComparison.Ordinal), ausente, nulo);
        ConteudoDoModeloInput conteudo = CenarioDoHandlerDoModelo.Conteudo(CenarioDoHandlerDoModelo.Item("CERTIFICADO", 0));

        Result<Guid> resultado = await _cenario.CriarAsync(conteudo with { Paginas = [pagina, conteudo.Paginas![1]] });

        resultado.Errors.Should().Contain(
            e => e.Field == "conteudo.paginas[0].apresentacao.titulo" && e.Error.Code == EstruturaFormularioErrorCodes.PaginaTituloInvalido);
    }

    [Theory(DisplayName = "A página do modelo sem o campo que o contrato não exige continua aceita")]
    [MemberData(nameof(PaginasAceitas))]
    public void Pagina_SemCampoOpcional_ContinuaAceita(string ausente, bool nulo)
    {
        Recusas(Conteudo(pagina: Ler<PaginaDoFormularioInput>(Pagina, ausente, nulo))).Should().BeEmpty();
    }

    [Theory(DisplayName = "O termo do modelo sem o campo que o contrato exige continua recusado com o código e o caminho de sempre")]
    [MemberData(nameof(TermosRecusados))]
    public void Termo_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string ausente, string campo, string codigo, bool nulo)
    {
        Recusas(Conteudo(termo: Ler<TermoExigidoInput>(Termo, ausente, nulo))).Should().Contain(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "O termo do modelo sem o campo que o contrato não exige continua aceito")]
    [MemberData(nameof(TermosAceitos))]
    public void Termo_SemCampoOpcional_ContinuaAceito(string ausente, bool nulo)
    {
        Recusas(Conteudo(termo: Ler<TermoExigidoInput>(Termo, ausente, nulo))).Should().BeEmpty();
    }

    private static ConteudoDoModeloInput ConteudoSemALista(string lista, bool nulo) =>
        nulo
            ? CorpoJsonDeTeste.LerComNulo(CenarioDoHandlerDoModelo.Conteudo(CenarioDoHandlerDoModelo.Item("CERTIFICADO", 0)), lista)
            : CorpoJsonDeTeste.LerSem(CenarioDoHandlerDoModelo.Conteudo(CenarioDoHandlerDoModelo.Item("CERTIFICADO", 0)), lista);

    [Theory(DisplayName = "A lista do conteúdo ausente ou nula é recusada como obrigatória, no campo dela")]
    [MemberData(nameof(ListasObrigatorias))]
    public void Lista_AusenteOuNula_RecusadaComoObrigatoria(string lista, bool nulo)
    {
        Recusas(ConteudoSemALista(lista, nulo)).Should().ContainSingle().Which.Should().Match<FieldError>(
            e => e.Field == lista && e.Error.Code == CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "As quatro listas ausentes voltam em quatro recusas, na ordem do conteúdo, e a página e o título seguem como estavam")]
    public void Listas_TodasAusentes_VoltamNaOrdemDoConteudo()
    {
        ConteudoDoModeloInput conteudo = CenarioDoHandlerDoModelo.Conteudo() with { Itens = null, Termos = null, Pressupostos = null, Grupos = null };

        Recusas(conteudo).Select(static e => e.Field).Should().Equal("itens", "termos", "pressupostos", "grupos");
    }

    [Fact(DisplayName = "As quatro listas do conteúdo vazias declaram nenhum, sem recusa")]
    public void Listas_Vazias_DeclaramNenhumSemRecusa()
    {
        LeituraDoConteudo leitura = new(new Dictionary<string, string>(StringComparer.Ordinal));

        ConteudoLido lido = leitura.Ler(CenarioDoHandlerDoModelo.Conteudo());

        leitura.Recusas.Should().BeEmpty();
        lido.ParaConteudo().Should().Match<ConteudoDoModelo>(c => c.Itens.Count == 0 && c.Termos.Count == 0 && c.Pressupostos.Count == 0 && c.Grupos.Count == 0);
    }

    [Theory(DisplayName = "Ao criar, a lista ausente ou nula sai junto da outra recusa, e o modelo não é gravado")]
    [MemberData(nameof(ListasObrigatorias))]
    public async Task Criar_ListaAusenteOuNula_SaiJuntoDaOutraRecusa(string lista, bool nulo)
    {
        ConteudoDoModeloInput conteudo = CenarioDoHandlerDoModelo.ComSegundaPagina(ConteudoSemALista(lista, nulo), "PAGINA RUIM");

        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"conteudo.{lista}", CodigosDeValidacao.Obrigatorio),
            ("conteudo.paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido),
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Ao atualizar, a lista ausente ou nula sai junto da outra recusa, e o modelo não muda")]
    [MemberData(nameof(ListasObrigatorias))]
    public async Task Atualizar_ListaAusenteOuNula_SaiJuntoDaOutraRecusa(string lista, bool nulo)
    {
        ModeloFormulario existente = CenarioDoHandlerDoModelo.Existente(tipo: null);
        ConteudoDoModelo conteudoAntes = existente.Conteudo;
        ConteudoDoModeloInput conteudo = CenarioDoHandlerDoModelo.ComSegundaPagina(ConteudoSemALista(lista, nulo), "PAGINA RUIM");

        Result resultado = await _cenario.AtualizarAsync(existente, conteudo, tipo: null);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"conteudo.{lista}", CodigosDeValidacao.Obrigatorio),
            ("conteudo.paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido),
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
        existente.Conteudo.Should().BeSameAs(conteudoAntes);
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}

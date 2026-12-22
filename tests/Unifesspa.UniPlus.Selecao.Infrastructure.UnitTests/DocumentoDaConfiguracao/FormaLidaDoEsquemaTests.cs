namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>A normalização se guia pelo que o esquema declara: os campos só de leitura e as partes com chave saem dele.</summary>
public sealed class FormaLidaDoEsquemaTests
{
    private static readonly FormaDoNo Raiz = new EsquemaDoDocumentoDaConfiguracao().Forma;

    // O caminho nomeia as propriedades separadas por barra, e "[]" desce para os elementos de uma lista.
    private static FormaDoNo Em(string caminho)
    {
        ArgumentNullException.ThrowIfNull(caminho);

        return caminho.Split('/').Aggregate(Raiz, static (no, passo) => passo == "[]" ? no.Itens! : no.Propriedades[passo]);
    }

    [Theory(DisplayName = "Os campos só de leitura do esquema são marcados, na raiz e nos blocos")]
    [InlineData("id")]
    [InlineData("versao")]
    [InlineData("publicadoEm")]
    [InlineData("tiposDeAto")]
    [InlineData("identificacao/unidadeAdministradoraNome")]
    [InlineData("distribuicaoVagas/[]/quadro")]
    public void CampoSomenteLeitura_EMarcado(string caminho) => Em(caminho).SomenteLeitura.Should().BeTrue();

    [Theory(DisplayName = "O campo editável não é marcado como só de leitura")]
    [InlineData("identificacao")]
    [InlineData("identificacao/nome")]
    [InlineData("identificacao/unidadeAdministradoraCodigo")]
    [InlineData("etapas/[]/chave")]
    public void CampoEditavel_NaoEMarcado(string caminho) => Em(caminho).SomenteLeitura.Should().BeFalse();

    [Fact(DisplayName = "O nó referido traz as localizações do ponto e do destino na ordem de expansão")]
    public void NoComReferencia_TemLocalizacoesDoPontoEDoDestino() =>
        Em("etapas/[]").Localizacoes.Should().Equal("documento.schema.json#/properties/etapas/items", "etapas.schema.json#");

    [Theory]
    [InlineData("identificacao/nome", "string", false, false)]
    [InlineData("taxaDeInscricao/valor", "number", true, false)]
    [InlineData("versao", "integer", true, false)]
    [InlineData("publicadoEm", "string", false, false)]
    public void TipoDeclarado_EReconhecido(string caminho, string tipo, bool numerico, bool aceitaNulo)
    {
        FormaDoNo forma = Em(caminho);
        forma.TiposDeclarados.Should().Contain(tipo);
        forma.Numerico.Should().Be(numerico);
        forma.AceitaNulo.Should().Be(aceitaNulo);
    }

    [Theory]
    [InlineData("publicadoEm", true)]
    [InlineData("identificacao/nome", false)]
    [InlineData("taxaDeInscricao/valor", false)]
    public void FormatoDoCampo_IndicaInstante(string caminho, bool instante) =>
        Em(caminho).Instante.Should().Be(instante);

    [Fact]
    public void TiposEmLista_SaoReconhecidos()
    {
        FormaDoNo forma = Em("distribuicaoVagas/[]/referenciaDemograficaCodigo");
        forma.TiposDeclarados.Should().Equal("string", "null");
        forma.Numerico.Should().BeFalse();
        forma.AceitaNulo.Should().BeTrue();
    }

    [Theory(DisplayName = "A parte que exige chave sai do esquema com o tipo e o escopo da chave")]
    [InlineData("etapas/[]", "etapa", EscopoDaChave.Documento)]
    [InlineData("cronograma/fases/[]", "fase", EscopoDaChave.Documento)]
    [InlineData("documentosExigidos/exigencias/[]", "exigencia", EscopoDaChave.Documento)]
    [InlineData("etapas/[]/bancas/[]", "banca", EscopoDaChave.Documento)]
    [InlineData("cronograma/fases/[]/bancasRequeridas/[]", "banca", EscopoDaChave.Documento)]
    [InlineData("etapas/[]/itensDeAvaliacao/[]", "item", EscopoDaChave.ParteAncestral)]
    [InlineData("etapas/[]/escalaDeAtendimento/[]", "nivel", EscopoDaChave.ParteAncestral)]
    public void ParteComChave_TemTipoEEscopo(string caminho, string tipo, EscopoDaChave escopo) =>
        Em(caminho).Parte.Should().Be(new ParteComChave(tipo, escopo));

    [Fact(DisplayName = "Só as partes com chave do esquema têm tipo de parte, e o tipo nasce do título da chave")]
    public void PartesComChave_SaoAsDoEsquema()
    {
        string[] tipos = [.. Descendentes(Raiz, 6).Select(static no => no.Parte).OfType<ParteComChave>().Select(static parte => parte.Tipo).Distinct().Order(StringComparer.Ordinal)];

        tipos.Should().Equal("banca", "etapa", "exigencia", "fase", "item", "nivel");
    }

    // O esquema é recursivo (o predicado contém predicados): limita a profundidade para descer só o que importa.
    private static IEnumerable<FormaDoNo> Descendentes(FormaDoNo no, int profundidade)
    {
        if (profundidade == 0)
        {
            return [];
        }

        IEnumerable<FormaDoNo> filhos = no.Propriedades.Values.Concat(no.Itens is null ? [] : [no.Itens]);
        return filhos.SelectMany(filho => Descendentes(filho, profundidade - 1)).Prepend(no);
    }
    [Theory]
    [InlineData("formularios/[]", "codigo")]
    [InlineData("etapas/[]", "chave")]
    [InlineData("formularios", null)]
    public void IdentidadeDoItem_RefleteEsquema(string caminho, string? identidade) =>
        Em(caminho).PropriedadeIdentificadora.Should().Be(identidade);

    [Theory]
    [InlineData("ausente")]
    [InlineData("naoTextual")]
    [InlineData("naoObrigatoria")]
    [InlineData("semTipoObjeto")]
    public void IdentificadoraInvalida_Recusada(string defeito)
    {
        ArquivosDoEsquema arquivos = ArquivosDoEsquema.DoAssembly();
        InvalidarIdentificadora(arquivos.PorNome["formulario.schema.json"].AsObject(), defeito);
        Action ler = () => _ = new FormaLidaDoEsquema(arquivos).Raiz.Propriedades["formularios"].Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadora*codigo*");
    }

    private static void InvalidarIdentificadora(JsonObject formulario, string defeito)
    {
        if (defeito == "ausente")
        {
            formulario["properties"]!.AsObject().Remove("codigo");
        }
        else if (defeito == "naoTextual")
        {
            formulario["properties"]!["codigo"] = JsonNode.Parse("""{"type":"integer"}""");
        }
        else
        {
            InvalidarItem(formulario, defeito);
        }
    }

    private static void InvalidarItem(JsonObject formulario, string defeito)
    {
        if (defeito == "naoObrigatoria")
        {
            RemoverObrigatoriedade(formulario);
        }
        else
        {
            formulario.Remove("type");
        }
    }

    private static void RemoverObrigatoriedade(JsonObject formulario)
    {
        JsonArray obrigatorias = formulario["required"]!.AsArray();
        obrigatorias.RemoveAt(obrigatorias.ToList().FindIndex(no => no?.GetValue<string>() == "codigo"));
    }

    [Theory]
    [InlineData("anyOf", "required")]
    [InlineData("oneOf", "required")]
    [InlineData("anyOf", "type")]
    [InlineData("oneOf", "type")]
    [InlineData("then", "required")]
    [InlineData("else", "type")]
    public void IdentificadoraApenasEmAlternativa_Recusada(string alternativa, string restricao)
    {
        string geral = restricao == "required" ? "\"properties\":{\"codigo\":{\"type\":\"string\"}}" : "\"required\":[\"codigo\"]";
        string condicional = restricao == "required" ? "\"required\":[\"codigo\"]" : "\"properties\":{\"codigo\":{\"type\":\"string\"}}";
        string ramo = alternativa is "then" or "else" ? $"{{{condicional}}}" : $"[{{{condicional}}}]";
        FormaDoNo lista = ListaDe("{\"x-propriedadeIdentificadora\":\"codigo\",\"items\":{\"type\":\"object\"," + geral + ",\"" + alternativa + "\":" + ramo + "}}");

        Action ler = () => _ = lista.Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadora*codigo*");
    }

    [Fact]
    public void AnotacaoEmAllOfSeparadoDeItems_EReconhecida()
    {
        FormaDoNo lista = ListaDe("""{"allOf":[{"x-propriedadeIdentificadora":"codigo"},{"items":{"type":"object","required":["codigo"],"properties":{"codigo":{"type":"string"}}}}]}""");
        lista.Itens!.PropriedadeIdentificadora.Should().Be("codigo");
    }

    [Theory]
    [InlineData("""{"properties":{"codigo":{"$ref":"#/$defs/texto"}}}""", """{"type":"string"}""", """{"required":["codigo"]}""", true)]
    [InlineData("""{"anyOf":[{"properties":{"codigo":{"$ref":"#/$defs/texto"}}}]}""", """{"type":"string"}""", """{"required":["codigo"]}""", false)]
    [InlineData("""{"properties":{"codigo":{"$ref":"#/$defs/texto"}}}""", """{"type":"integer"}""", """{"required":["codigo"]}""", false)]
    [InlineData("""{"properties":{"codigo":{"$ref":"#/$defs/texto"}}}""", """{"type":"string"}""", """{}""", false)]
    public void IdentificadoraCompostaPorReferenciaEAllOf_ValidaTrechosSempreAplicaveis(string declaracao, string tipo, string obrigatorias, bool valida)
    {
        FormaDoNo lista = ListaComIdentificadoraComposta(declaracao, tipo, obrigatorias);

        if (valida)
        {
            lista.Itens!.PropriedadeIdentificadora.Should().Be("codigo");
        }
        else
        {
            Action ler = () => _ = lista.Itens;
            ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadora*codigo*");
        }
    }

    private static FormaDoNo ListaComIdentificadoraComposta(string declaracao, string tipo, string obrigatorias)
    {
        ArquivosDoEsquema arquivos = ArquivosDoEsquema.DoAssembly();
        JsonObject raiz = arquivos.PorNome["documento.schema.json"].AsObject();
        raiz["properties"] = JsonNode.Parse("""{"lista":{"x-propriedadeIdentificadora":"codigo","items":{"$ref":"#/$defs/item"}}}""");
        raiz["$defs"] = new JsonObject
        {
            ["item"] = JsonNode.Parse("""{"type":"object","allOf":[{"$ref":"#/$defs/declaracao"},{"$ref":"#/$defs/obrigatorias"}]}"""),
            ["declaracao"] = JsonNode.Parse(declaracao),
            ["texto"] = JsonNode.Parse(tipo),
            ["obrigatorias"] = JsonNode.Parse(obrigatorias),
        };
        return new FormaLidaDoEsquema(arquivos).Raiz.Propriedades["lista"];
    }

    [Fact]
    public void AnotacaoNula_EquivaleAAusente()
    {
        FormaDoNo lista = ListaDe("""{"x-propriedadeIdentificadora":null,"items":{"type":"object","required":["codigo"],"properties":{"codigo":{"type":"string"}}}}""");

        lista.Itens!.PropriedadeIdentificadora.Should().BeNull();
    }

    [Fact]
    public void ItensApenasEmThen_SemAnotacao_SaoColetados()
    {
        FormaDoNo lista = ListaDe("""{"then":{"items":{"type":"string"}}}""");

        lista.Itens.Should().NotBeNull();
        lista.Itens!.TiposDeclarados.Should().Contain("string");
    }

    [Theory]
    [InlineData("""{"x-propriedadeIdentificadora":"codigo"}""")]
    [InlineData("""{"x-propriedadeIdentificadora":"codigo","then":{"items":{"type":"object"}}}""")]
    public void AnotacaoSemItensSempreAplicaveis_Recusada(string esquema)
    {
        FormaDoNo lista = ListaDe(esquema);

        Action ler = () => _ = lista.Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadora*codigo*items sempre aplicável*");
    }

    [Theory]
    [InlineData("anyOf")]
    [InlineData("oneOf")]
    [InlineData("then")]
    [InlineData("else")]
    public void AnotacaoEmAlternativa_EIgnoradaEItensCondicionaisContinuamColetados(string alternativa)
    {
        string condicional = "\"x-propriedadeIdentificadora\":\"codigo\",\"items\":{\"type\":\"string\"}";
        string ramo = alternativa is "then" or "else" ? $"{{{condicional}}}" : $"[{{{condicional}}}]";
        FormaDoNo lista = ListaDe("{\"items\":{\"type\":\"integer\"},\"" + alternativa + "\":" + ramo + "}");
        lista.Itens!.TiposDeclarados.Should().Contain("integer");
        lista.Itens.TiposDeclarados.Should().Contain("string");
        lista.Itens.PropriedadeIdentificadora.Should().BeNull();
    }

    [Fact]
    public void TipoObjetoApenasEmAlternativa_IdentificadoraRecusada()
    {
        FormaDoNo lista = ListaDe("""{"x-propriedadeIdentificadora":"codigo","items":{"required":["codigo"],"properties":{"codigo":{"type":"string"}},"anyOf":[{"type":"object"}]}}""");
        Action ler = () => _ = lista.Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadora*codigo*");
    }

    [Fact]
    public void AnotacoesDiferentes_Recusadas()
    {
        FormaDoNo lista = ListaDe("""{"allOf":[{"x-propriedadeIdentificadora":"codigo"},{"x-propriedadeIdentificadora":"outro","items":{}}]}""");
        Action ler = () => _ = lista.Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*identificadoras diferentes*codigo*outro*");
    }

    [Fact]
    public void ItemComParteEAnotacao_PrefereAnotacao()
    {
        FormaDoNo lista = ListaDe("""{"x-propriedadeIdentificadora":"codigo","items":{"type":"object","required":["codigo","chave"],"properties":{"codigo":{"type":"string"},"chave":{"type":"string","title":"Chave da etapa"}}}}""");
        lista.Itens!.Parte.Should().NotBeNull();
        lista.Itens.PropriedadeIdentificadora.Should().Be("codigo");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItemCompartilhado_IdentidadeNaoVazaEntreListas(bool identificadaPrimeiro)
    {
        ArquivosDoEsquema arquivos = ArquivosDoEsquema.DoAssembly();
        JsonObject raiz = arquivos.PorNome["documento.schema.json"].AsObject();
        raiz["properties"] = JsonNode.Parse("""{"com":{"x-propriedadeIdentificadora":"codigo","$ref":"#/$defs/lista"},"sem":{"$ref":"#/$defs/lista"}}""");
        raiz["$defs"] = JsonNode.Parse("""{"lista":{"items":{"$ref":"#/$defs/item"}},"item":{"type":"object","required":["codigo"],"properties":{"codigo":{"type":"string"}}}}""");
        FormaDoNo forma = new FormaLidaDoEsquema(arquivos).Raiz;
        FormaDoNo primeiro = forma.Propriedades[identificadaPrimeiro ? "com" : "sem"].Itens!;
        FormaDoNo segundo = forma.Propriedades[identificadaPrimeiro ? "sem" : "com"].Itens!;
        primeiro.PropriedadeIdentificadora.Should().Be(identificadaPrimeiro ? "codigo" : null);
        segundo.PropriedadeIdentificadora.Should().Be(identificadaPrimeiro ? null : "codigo");
    }

    [Theory(DisplayName = "O valor do campo omitido sai do esquema")]
    [InlineData("formularios/[]/itens/[]/pedirConfirmacao", "false")]
    [InlineData("cronograma/fases/[]/noMesmoMomentoDaAnterior", "false")]
    [InlineData("cronograma/fases/[]/regraRecurso/guardaDaVaga", "\"ATE_O_RESULTADO_DEFINITIVO\"")]
    [InlineData("documentosExigidos/exigencias/[]/formatosPermitidos/qualquer", "false")]
    [InlineData("documentosExigidos/regrasDeComprovacao/[]/quantidadeMinima", "1")]
    [InlineData("opcoesDeCurso/indicaCursoDaListaDeEspera", "false")]
    [InlineData("divulgacao", """{"camposPublicos":["NUMERO_INSCRICAO"]}""")]
    [InlineData("divulgacao/camposPublicos", null)]
    [InlineData("fada/aplica", null)]
    [InlineData("identificacao/nome", null)]
    public void ValorNaOmissao_SaiDoEsquema(string caminho, string? valor) => Em(caminho).ValorNaOmissao?.ToJsonString().Should().Be(valor);

    [Fact(DisplayName = "Valores na omissão diferentes no mesmo ponto do esquema são recusados")]
    public void ValoresNaOmissaoDiferentes_Recusados()
    {
        FormaDoNo lista = ListaDe("""{"items":{"allOf":[{"x-valorNaOmissao":1},{"x-valorNaOmissao":2}]}}""");
        Action ler = () => _ = lista.Itens;
        ler.Should().Throw<InvalidOperationException>().WithMessage("*valores na omissão diferentes*1, 2*");
    }

    [Fact(DisplayName = "O padrão do esquema sem a anotação não vale na omissão")]
    public void DefaultSemAnotacao_NaoELido() => ListaDe("""{"items":{"default":1}}""").Itens!.ValorNaOmissao.Should().BeNull();

    private static FormaDoNo ListaDe(string esquema)
    {
        ArquivosDoEsquema arquivos = ArquivosDoEsquema.DoAssembly();
        arquivos.PorNome["documento.schema.json"]["properties"] = new JsonObject { ["lista"] = JsonNode.Parse(esquema) };
        return new FormaLidaDoEsquema(arquivos).Raiz.Propriedades["lista"];
    }
}

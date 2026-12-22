namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.ComparacaoDeTeste;

/// <summary>
/// O que continua sendo mudança: a troca de ordem nas listas cuja posição o registro publicado grava e, nas demais, qualquer
/// valor diferente e qualquer item a mais, a menos ou repetido, apontados na posição do arquivo enviado.
/// </summary>
public sealed class MudancaVerdadeiraNaComparacaoTests
{
    [Fact]
    public void Comparar_FasesEmOutraOrdem_ApontaATroca() =>
        Ponteiros("""{"cronograma":{"fases":[{"chave":"a"},{"chave":"b"}]}}""", """{"cronograma":{"fases":[{"chave":"b"},{"chave":"a"}]}}""")
            .Should().Equal("/cronograma/fases");

    [Fact]
    public void Comparar_EtapasEmOutraOrdem_ApontaATroca() =>
        Ponteiros("""{"etapas":[{"chave":"a"},{"chave":"b"}]}""", """{"etapas":[{"chave":"b"},{"chave":"a"}]}""").Should().Equal("/etapas");

    [Fact]
    public void Comparar_FormulariosEmOutraOrdem_ApontaATroca() =>
        Ponteiros("""{"formularios":[{"codigo":"A"},{"codigo":"B"}]}""", """{"formularios":[{"codigo":"B"},{"codigo":"A"}]}""").Should().Equal("/formularios");

    [Fact]
    public void Comparar_CriteriosDeDesempateEmOutraOrdem_ApontaCadaPosicao() =>
        Ponteiros(
            """{"classificacao":{"criteriosDeDesempate":[{"regra":{"codigo":"A"}},{"regra":{"codigo":"B"}}]}}""",
            """{"classificacao":{"criteriosDeDesempate":[{"regra":{"codigo":"B"}},{"regra":{"codigo":"A"}}]}}""")
            .Should().Equal("/classificacao/criteriosDeDesempate/0/regra/codigo", "/classificacao/criteriosDeDesempate/1/regra/codigo");

    [Fact]
    public void Comparar_OrdemTrocadaEntreDoisItens_ApontaOsDoisNaPosicaoEnviada() =>
        Ponteiros(
            Formulario("""{"itens":[{"codigoDoDado":"A","ordem":0},{"codigoDoDado":"B","ordem":1},{"codigoDoDado":"C","ordem":2}]}"""),
            Formulario("""{"itens":[{"codigoDoDado":"C","ordem":2},{"codigoDoDado":"B","ordem":0},{"codigoDoDado":"A","ordem":1}]}"""))
            .Should().Equal("/formularios/0/itens/1/ordem", "/formularios/0/itens/2/ordem");

    [Fact]
    public void Comparar_OrdemTrocadaEntreItemEGrupo_ApontaOsDois() =>
        Ponteiros(
            Formulario("""{"itens":[{"codigoDoDado":"A","ordem":0}],"grupos":[{"codigo":"G","ordem":1}]}"""),
            Formulario("""{"itens":[{"codigoDoDado":"A","ordem":1}],"grupos":[{"codigo":"G","ordem":0}]}"""))
            .Should().Equal("/formularios/0/itens/0/ordem", "/formularios/0/grupos/0/ordem");

    [Theory]
    [InlineData("""{"itens":[{"codigoDoDado":"A","ordem":0},{"codigoDoDado":"B","ordem":1}]}""", """{"itens":[{"codigoDoDado":"B","ordem":1},{"codigoDoDado":"A"}]}""", "itens/1/ordem")]
    [InlineData("""{"grupos":[{"codigo":"G","ordem":0}]}""", """{"grupos":[{"codigo":"G"}]}""", "grupos/0/ordem")]
    [InlineData("""{"grupos":[{"codigo":"G","subitens":[{"codigoDoDado":"A","ordem":0}]}]}""", """{"grupos":[{"codigo":"G","subitens":[{"codigoDoDado":"A"}]}]}""", "grupos/0/subitens/0/ordem")]
    public void Comparar_OrdemOmitida_ApontaOCampo(string gravado, string enviado, string ponteiro) =>
        Ponteiros(Formulario(gravado), Formulario(enviado)).Should().Equal("/formularios/0/" + ponteiro);

    [Fact]
    public void Comparar_NumeroDaChamadaTrocadoNoCadastroDeReserva_ApontaAMudanca() =>
        Ponteiros(
            """{"cadastroDeReserva":[{"numeroDaChamada":1,"pessoasDaReservaPorVaga":0},{"numeroDaChamada":2,"pessoasDaReservaPorVaga":2}]}""",
            """{"cadastroDeReserva":[{"numeroDaChamada":2,"pessoasDaReservaPorVaga":0},{"numeroDaChamada":3,"pessoasDaReservaPorVaga":2}]}""")
            .Should().Equal("/cadastroDeReserva/0/pessoasDaReservaPorVaga", "/cadastroDeReserva/1/numeroDaChamada", "/cadastroDeReserva/1/pessoasDaReservaPorVaga");

    [Theory]
    [InlineData("paginas", "codigo")]
    [InlineData("termos", "codigo")]
    public void Comparar_PaginasOuTermosEmOutraPosicao_ApontaCadaPosicao(string lista, string campo) =>
        Ponteiros(
            Formulario($$$"""{"{{{lista}}}":[{"{{{campo}}}":"A"},{"{{{campo}}}":"B"}]}"""),
            Formulario($$$"""{"{{{lista}}}":[{"{{{campo}}}":"B"},{"{{{campo}}}":"A"}]}"""))
            .Should().Equal($"/formularios/0/{lista}/0/{campo}", $"/formularios/0/{lista}/1/{campo}");

    [Theory]
    [InlineData("""{"cronograma":{"fases":[{"chave":"f","bancasRequeridas":""", "}]}}", "/cronograma/fases/0/bancasRequeridas")]
    [InlineData("""{"etapas":[{"chave":"e","bancas":""", "}]}", "/etapas/0/bancas")]
    public void Comparar_BancasDoMesmoTipoEmOutraOrdem_ApontaATroca(string antes, string depois, string lista) =>
        Ponteiros(
            antes + """[{"chave":"a","tipoBancaCodigo":"T"},{"chave":"b","tipoBancaCodigo":"T"},{"chave":"c","tipoBancaCodigo":"U"}]""" + depois,
            antes + """[{"chave":"c","tipoBancaCodigo":"U"},{"chave":"b","tipoBancaCodigo":"T"},{"chave":"a","tipoBancaCodigo":"T"}]""" + depois)
            .Should().ContainSingle().Which.Should().StartWith(lista);

    [Fact]
    public void Comparar_DestinosDaMesmaOrigemEmOutraOrdem_ApontaCadaPosicaoEnviada() =>
        Ponteiros(Destinos("A>X", "A>Y", "B>X"), Destinos("B>X", "A>Y", "A>X"))
            .Should().Equal("/ordemDeRemanejamento/destinos/1/modalidadeDestinoCodigo", "/ordemDeRemanejamento/destinos/2/modalidadeDestinoCodigo");

    [Fact]
    public void Comparar_DestinosDeOrigensDiferentesEmOutraOrdem_NaoApontaDiferenca() =>
        Ponteiros(Destinos("A>X", "A>Y", "B>X"), Destinos("B>X", "A>X", "A>Y")).Should().BeEmpty();

    [Fact]
    public void Comparar_CondicaoDoPublicoEmOutraOrdem_ApontaCadaPosicao() =>
        Ponteiros(
            """{"etapas":[{"chave":"e","condicaoDoPublico":[[{"codigoDoDado":"A","operador":"IGUAL","valor":true}],[{"codigoDoDado":"B","operador":"IGUAL","valor":true}]]}]}""",
            """{"etapas":[{"chave":"e","condicaoDoPublico":[[{"codigoDoDado":"B","operador":"IGUAL","valor":true}],[{"codigoDoDado":"A","operador":"IGUAL","valor":true}]]}]}""")
            .Should().Equal("/etapas/0/condicaoDoPublico/0/0/codigoDoDado", "/etapas/0/condicaoDoPublico/1/0/codigoDoDado");

    [Fact]
    public void Comparar_ValorDiferenteEmListaSemOrdem_ApontaAPosicaoEnviada() =>
        Ponteiros(Condicoes("A=1", "B=2", "C=3"), Condicoes("C=3", "B=9", "A=1")).Should().Equal(PonteiroDasCondicoes + "/1/valor");

    [Fact]
    public void Comparar_ItemAMaisEmListaSemOrdem_ApontaAPosicaoEnviada() =>
        Ponteiros(Condicoes("A=1", "B=2"), Condicoes("B=2", "C=3", "A=1")).Should().Equal(PonteiroDasCondicoes + "/1");

    [Fact]
    public void Comparar_ItemAMenosEmListaSemOrdem_ApontaALista() =>
        Ponteiros(Condicoes("A=1", "B=2", "C=3"), Condicoes("C=3", "A=1")).Should().Equal(PonteiroDasCondicoes);

    [Fact]
    public void Comparar_ItemRepetidoEmListaSemOrdem_ApontaARepeticao() =>
        Ponteiros(Condicoes("A=1", "B=2"), Condicoes("B=2", "A=1", "A=1")).Should().Equal(PonteiroDasCondicoes + "/2");

    [Fact]
    public void Comparar_RepeticaoTrocadaDeItemEmListaSemOrdem_ApontaODiferente() =>
        Ponteiros(Condicoes("A=1", "A=1", "B=1"), Condicoes("B=1", "B=1", "A=1")).Should().Equal(PonteiroDasCondicoes + "/1/codigoDoDado");

    [Fact]
    public void Comparar_PublicacaoAlteradaEmOutraOrdem_ApontaOCampoDaPublicacaoDeMesmaIdentidade() =>
        Ponteiros(
            Publicacoes("""{"atoCodigo":"R","papel":"PRELIMINAR","bancaResponsavelChave":"a"},{"atoCodigo":"R","papel":"DEFINITIVO","bancaResponsavelChave":"b"}"""),
            Publicacoes("""{"atoCodigo":"R","papel":"DEFINITIVO","bancaResponsavelChave":"c"},{"atoCodigo":"R","papel":"PRELIMINAR","bancaResponsavelChave":"b"}"""))
            .Should().Equal("/etapas/0/publicacoesPrevistas/0/bancaResponsavelChave", "/etapas/0/publicacoesPrevistas/1/bancaResponsavelChave");

    [Theory]
    [InlineData("""[{"chave":"b"},{"chave":"a","obrigatorio":true}]""", "/documentosExigidos/exigencias/1/obrigatorio", TipoDaAlteracao.CampoAlterado)]
    [InlineData("""[{"chave":"b"},{"chave":"c"},{"chave":"a"}]""", "/documentosExigidos/exigencias/1", TipoDaAlteracao.ParteIncluida)]
    [InlineData("""[{"chave":"b"}]""", "/documentosExigidos/exigencias", TipoDaAlteracao.ParteRetirada)]
    public void Comparar_MudancaNasExigenciasEmOutraOrdem_ApontaSoAMudanca(string enviadas, string ponteiro, TipoDaAlteracao tipo) =>
        Comparar("""{"documentosExigidos":{"exigencias":[{"chave":"a"},{"chave":"b"}]}}""", $$$"""{"documentosExigidos":{"exigencias":{{{enviadas}}}}}""")
            .Itens.Select(static item => (item.Ponteiro, item.Tipo)).Should().Equal((ponteiro, tipo));

    private const string PonteiroDasCondicoes = "/documentosExigidos/exigencias/0/condicoes/0";

    private static IEnumerable<string> Ponteiros(string gravada, string arquivo) => Comparar(gravada, arquivo).Itens.Select(static item => item.Ponteiro);

    private static string Formulario(string conteudo) => $$$"""{"formularios":[{"codigo":"F",{{{conteudo[1..]}}}]}""";

    private static string Condicoes(params string[] comparacoes) =>
        $$$"""{"documentosExigidos":{"exigencias":[{"chave":"ex","condicoes":[[{{{string.Join(',', comparacoes.Select(static comparacao => $$$"""{"codigoDoDado":"{{{comparacao[0]}}}","operador":"IGUAL","valor":{{{comparacao[2]}}}}"""))}}}]]}]}}""";

    private static string Destinos(params string[] pares) =>
        $$$"""{"ordemDeRemanejamento":{"destinos":[{{{string.Join(',', pares.Select(static par => $$$"""{"modalidadeOrigemCodigo":"{{{par[0]}}}","modalidadeDestinoCodigo":"{{{par[2]}}}"}"""))}}}]}}""";

    private static string Publicacoes(string itens) => $$$"""{"etapas":[{"chave":"e","publicacoesPrevistas":[{{{itens}}}]}]}""";
}

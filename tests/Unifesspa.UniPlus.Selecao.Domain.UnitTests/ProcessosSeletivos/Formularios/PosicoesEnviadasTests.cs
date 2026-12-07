namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PosicoesEnviadasTests
{
    [Theory]
    [InlineData("itens[0]", "itens[1]")]
    [InlineData("grupos[0]", "grupos[1]")]
    [InlineData("grupos[0].subitens[0]", "grupos[1].subitens[1]")]
    [InlineData("paginas[0]", "paginas[1]")]
    [InlineData("termos[0]", "termos[1]")]
    public void CaminhoEnviado_OrdemDiferenteDaDeclarada_UsaCodigosNaOrdemEnviada(string caminho, string esperado)
    {
        PosicoesEnviadas posicoes = Posicoes();
        RegraDoFormulario regra = new(caminho, [], null, 0);

        posicoes.CaminhoEnviado(Coleta(), regra).Should().Be(esperado);
    }

    [Theory]
    [InlineData("itens[0]")]
    [InlineData("grupos[0]")]
    [InlineData("grupos[0].subitens[0]")]
    [InlineData("paginas[0]")]
    [InlineData("termos[0]")]
    public void CaminhoEnviado_ParteNaoEnviada_RetornaNulo(string caminho)
    {
        PosicoesEnviadas posicoes = new([], [], new Dictionary<string, IReadOnlyList<string>>(), [], []);

        posicoes.CaminhoEnviado(Coleta(), new(caminho, [], null, 0)).Should().BeNull();
    }

    [Fact]
    public void DosTermosEnviados_EntradaDescartadaEOrdemInvertida_PreservaIndicesEnviados()
    {
        TermoDeclarado primeiro = new("A", 2, null, Obrigatoriedade.Sempre);
        TermoDeclarado segundo = new("A", 1, null, Obrigatoriedade.Sempre);
        PosicoesEnviadas posicoes = PosicoesEnviadas.DosTermosEnviados([primeiro, null, segundo]);
        posicoes.Termos.Should().Equal(2, 0);
    }

    [Fact]
    public void CaminhoEnviado_SubitemNaoEnviado_RetornaNulo()
    {
        PosicoesEnviadas posicoes = new([], ["GRUPO"], new Dictionary<string, IReadOnlyList<string>>(), [], []);

        posicoes.CaminhoEnviado(Coleta(), new("grupos[0].subitens[0]", [], null, 0)).Should().BeNull();
    }

    [Fact]
    public void CaminhoEnviado_CodigoRepetido_UsaPrimeiraPosicaoEPreservaSufixo()
    {
        PosicoesEnviadas posicoes = new(["ITEM", "ITEM"], [], new Dictionary<string, IReadOnlyList<string>>(), [], []);

        posicoes.CaminhoEnviado(Coleta(), new("itens[0].exibicao[0][0].codigoDoDado", [], null, 0))
            .Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }

    [Fact]
    public void CaminhoEnviado_ItemNovoComMesmoCodigo_IndependeDaIdentidade()
    {
        DadoColetado enviado = DadoColetadoDeTeste.Coletando("ITEM", 0).Construir();
        DadoColetado declarado = DadoColetadoDeTeste.Coletando("ITEM", 0).Construir();
        PosicoesEnviadas posicoes = new([enviado.DadoCodigo], [], new Dictionary<string, IReadOnlyList<string>>(), [], []);
        ColetaDoFormulario coleta = Coleta() with { Itens = [declarado.ParaGrafo()] };

        declarado.Id.Should().NotBe(enviado.Id);
        posicoes.CaminhoEnviado(coleta, new("itens[0]", [], null, 0)).Should().Be("itens[0]");
    }

    [Theory]
    [InlineData("itens[0]", "exibicao[0][1].codigoDoDado", "itens[1].regras.exibicao[0][1].dado")]
    [InlineData("itens[0]", "obrigatoriedade.quando[1][0].codigoDoDado", "itens[1].regras.obrigatoriedade.predicado[1][0].dado")]
    [InlineData("itens[0]", "impedimento.quando[0][0].codigoDoDado", "itens[1].regras.impedimento.quando[0][0].dado")]
    [InlineData("itens[0]", "restricoes[2].entradas[1].quando[0][0].codigoDoDado", "itens[1].regras.restricoes[2].entradas[1].quando[0][0].dado")]
    [InlineData("itens[0]", "restricoes[2].codigosDosDados", "itens[1].regras.restricoes[2].dados")]
    [InlineData("grupos[0]", "exibicao[0][0].codigoDoDado", "grupos[1].regras.exibicao[0][0].dado")]
    [InlineData("grupos[0].subitens[0]", "exibicao[0][0].codigoDoDado", "grupos[1].subitens[1].regras.exibicao[0][0].dado")]
    [InlineData("termos[0]", "obrigatoriedade.quando[0][0].codigoDoDado", "termos[1].regras.obrigatoriedade.predicado[0][0].dado")]
    [InlineData("paginas[0]", "exibicao[0][0].codigoDoDado", "paginas[1].exibicao[0][0].dado")]
    public void CampoDaCitacao_ParteEnviada_UsaNomesDoPedido(string caminho, string citacao, string esperado)
    {
        Posicoes().CampoDaCitacao(Coleta(), new(caminho, [], null, 0), citacao).Should().Be(esperado);
    }

    [Fact]
    public void Construtor_ListasAlteradasDepois_PreservaCodigosEnviados()
    {
        List<string> itens = ["ITEM"];
        List<string> subitens = ["CAMPO"];
        Dictionary<string, IReadOnlyList<string>> grupos = new() { ["GRUPO"] = subitens };
        PosicoesEnviadas posicoes = new(itens, ["GRUPO"], grupos, [], []);
        itens.Clear();
        subitens.Clear();
        grupos.Clear();

        posicoes.Itens.Should().Equal("ITEM");
        posicoes.SubitensPorGrupo["GRUPO"].Should().Equal("CAMPO");
    }

    private static PosicoesEnviadas Posicoes() => new(
        ["OUTRO", "ITEM"], ["OUTRO", "GRUPO"],
        new Dictionary<string, IReadOnlyList<string>> { ["GRUPO"] = ["OUTRO", "CAMPO"] },
        ["OUTRA", "PAGINA"], [1]);

    private static ColetaDoFormulario Coleta() => new(
        new(CodigoDoFormulario.Criar("INSCRICAO").Value!, null, true),
        [new ItemDoGrafo("ITEM", 0, null, [])],
        [new GrupoDoGrafo("GRUPO", 0, null, [], [new ItemDoGrafo("CAMPO", 0, null, [])])],
        [new PaginaDoGrafo("PAGINA", 0, [])], [new TermoDoGrafo("TERMO", [])]);
}

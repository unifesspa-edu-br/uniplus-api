namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public class CompletarConjuntoBasicoTests
{
    [Fact]
    public void Completar_ConteudoAntigo_SubstituiTodaASecao()
    {
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens[0];
        DadoColetadoInput antigo = nome with { Ordem = 40, Apresentacao = nome.Apresentacao! with { Rotulo = "Antigo", Ajuda = "Antiga" } };
        DadoColetadoInput retirado = EntradaDoDadoColetadoDeTeste.Coletando("RETIRADO", 2).NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao).Construir();
        PaginaDoFormularioInput secao = ConjuntoBasicoDaInscricao.Secao with { Apresentacao = new("Antiga") };
        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) resultado = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual([antigo, retirado], [], [secao]);
        resultado.Itens.Should().Equal(ConjuntoBasicoDaInscricao.Itens);
        resultado.Paginas.Should().Equal(ConjuntoBasicoDaInscricao.Secao);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Completar_ConteudoDoCliente_DeslocaSomenteSeColide(int ordem)
    {
        DadoColetadoInput cliente = EntradaDoDadoColetadoDeTeste.Coletando("QUILOMBOLA", ordem).NaSecao("DADOS").Construir();
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", ordem + 1).ComRotulo("Composição").NaSecao("DADOS").ComOcorrencias(1).Construir();
        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) resultado = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual([cliente], [grupo], []);
        int esperada = Math.Max(ordem, ConjuntoBasicoDaInscricao.Itens.Count);
        resultado.Itens.Single(i => i.DadoCodigo == cliente.DadoCodigo).Ordem.Should().Be(esperada);
        resultado.Grupos.Single().Ordem.Should().Be(esperada + 1);
        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) repetido = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(resultado.Itens, resultado.Grupos, resultado.Paginas);
        repetido.Itens.Should().BeEquivalentTo(resultado.Itens, o => o.WithStrictOrdering());
        repetido.Grupos.Should().BeEquivalentTo(resultado.Grupos);
        repetido.Paginas.Should().BeEquivalentTo(resultado.Paginas);
    }

    [Fact]
    public void Completar_ConteudoProprio_DevolveListasNaOrdem()
    {
        DadoColetadoInput primeiro = EntradaDoDadoColetadoDeTeste.Coletando("PRIMEIRO", 20).NaSecao("DADOS").Construir();
        DadoColetadoInput segundo = EntradaDoDadoColetadoDeTeste.Coletando("SEGUNDO", 30).NaSecao("DADOS").Construir();
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("GRUPO", 40).NaSecao("DADOS").Construir();
        GrupoColetadoInput outro = grupo with { Codigo = "OUTRO", Ordem = 35 };
        PaginaDoFormularioInput pagina = ConjuntoBasicoDaInscricao.Secao with { Codigo = "DADOS", Ordem = 1 };
        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) resultado = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual([segundo, primeiro], [grupo, outro], [pagina]);
        resultado.Itens.Select(static i => i.DadoCodigo).Should().Equal(ConjuntoBasicoDaInscricao.Itens.Select(static i => i.DadoCodigo).Concat(["PRIMEIRO", "SEGUNDO"]));
        resultado.Grupos.Select(static g => g.Codigo).Should().Equal("OUTRO", "GRUPO");
        resultado.Paginas.Select(static p => p.Codigo).Should().Equal(ConjuntoBasicoDaInscricao.CodigoDaSecao, "DADOS");
    }

    [Fact]
    public void Completar_SemBasicos_IncluiConjuntoInteiro()
    {
        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) resultado = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual([], [], []);
        resultado.Itens.Should().Equal(ConjuntoBasicoDaInscricao.Itens);
        resultado.Paginas.Should().Equal(ConjuntoBasicoDaInscricao.Secao);
    }
}

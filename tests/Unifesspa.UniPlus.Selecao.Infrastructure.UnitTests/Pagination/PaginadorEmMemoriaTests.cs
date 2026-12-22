namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Pagination;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

public sealed class PaginadorEmMemoriaTests
{
    [Fact]
    public void Paginar_IdaEVolta_PreservaOrdemEExtremos()
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> primeira = paginador.Paginar(conjunto.Itens, new(null, null, 2, PaginationDirection.Next), ["v", "c", "s", "n"]);
        PaginaEmMemoria<LinhaApurada> ultima = paginador.Paginar(conjunto.Itens, PedidoApos(primeira.Proximo, 2, PaginationDirection.Next), ["v", "c", "s", "n"]);
        PaginaEmMemoria<LinhaApurada> volta = paginador.Paginar(conjunto.Itens, PedidoApos(ultima.Anterior, 2, PaginationDirection.Prev), ["v", "c", "s", "n"]);
        primeira.Anterior.Should().BeNull();
        ultima.Proximo.Should().BeNull();
        volta.Itens.Should().Equal(primeira.Itens);
        ultima.Total.Should().Be(3);
    }

    [Fact]
    public void Paginar_FormaAlterada_RecusaCursor()
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> pagina = paginador.Paginar(conjunto.Itens, new(null, null, 1, PaginationDirection.Next), ["v", "c", "s", "n"]);
        Action continuar = () => paginador.Paginar(conjunto.Itens, PedidoApos(pagina.Proximo, 1, PaginationDirection.Next), ["v", "c", "s", "outro"]);
        continuar.Should().Throw<CursorAnchorMismatchException>();
    }

    [Fact]
    public void Paginar_PrevSemCursor_RetornaUltimos()
    {
        ConjuntoApurado conjunto = Criar();
        PaginaEmMemoria<LinhaApurada> pagina = new PaginadorEmMemoria().Paginar(
            conjunto.Itens, new(null, null, 2, PaginationDirection.Prev), ["v", "c", "s", "n"]);
        pagina.Itens.Should().Equal(conjunto.Itens.TakeLast(2));
    }

    [Fact]
    public void Paginar_CursorSemChave_Recusa()
    {
        Action continuar = () => new PaginadorEmMemoria().Paginar(
            Criar().Itens, new(Guid.NewGuid(), null, 1, PaginationDirection.Next), ["v", "c", "s", "n"]);
        continuar.Should().Throw<CursorAnchorMismatchException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Paginar_CadaParteAlterada_RecusaCursor(int indice)
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        string[] forma = ["v", "c", "s", "n"];
        PaginaEmMemoria<LinhaApurada> pagina = paginador.Paginar(conjunto.Itens, new(null, null, 1, PaginationDirection.Next), forma);
        forma[indice] = "alterada";
        Action continuar = () => paginador.Paginar(conjunto.Itens,
            PedidoApos(pagina.Proximo, 1, PaginationDirection.Next), forma);
        continuar.Should().Throw<CursorAnchorMismatchException>();
    }

    [Fact]
    public void Paginar_InscricaoDoCursorForaDoConjunto_UsaPosicaoDoId()
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> primeira = paginador.Paginar(conjunto.Itens, new(null, null, 1, PaginationDirection.Next), ["v"]);
        ConjuntoApurado filtrado = new(conjunto.Itens.Skip(1));
        PaginaEmMemoria<LinhaApurada> pagina = paginador.Paginar(filtrado.Itens,
            PedidoApos(primeira.Proximo, 2, PaginationDirection.Next), ["v"]);
        pagina.Itens.Should().Equal(filtrado.Itens);
        pagina.Total.Should().Be(2);
    }

    [Fact]
    public void Paginar_PaginaIntermediaria_TemPontosNosDoisSentidos()
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> primeira = paginador.Paginar(conjunto.Itens, new(null, null, 1, PaginationDirection.Next), ["v"]);
        PaginaEmMemoria<LinhaApurada> meio = paginador.Paginar(conjunto.Itens,
            PedidoApos(primeira.Proximo, 1, PaginationDirection.Next), ["v"]);
        meio.Anterior.Should().NotBeNull();
        meio.Proximo.Should().NotBeNull();
    }

    [Fact]
    public void Paginar_ConjuntoVazio_NaoEmitePontos()
    {
        PaginaEmMemoria<LinhaApurada> pagina = new PaginadorEmMemoria().Paginar(
            new ConjuntoApurado([]).Itens, new(null, null, 10, PaginationDirection.Next), ["v"]);
        pagina.Itens.Should().BeEmpty();
        pagina.Anterior.Should().BeNull();
        pagina.Proximo.Should().BeNull();
    }

    [Fact]
    public void Paginar_InscricaoSaiDoFiltro_ContinuaSemRepetirOuOmitir()
    {
        ConjuntoApurado original = CriarComSugestao();
        FiltroDaApuracao filtro = new(SugestaoNaApuracao.Deferir, null, null);
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> primeira = paginador.Paginar(original.Filtrar(filtro).Itens, new(null, null, 1, PaginationDirection.Next), ["v", "c", "DEFERIR", ""]);
        ConjuntoApurado atualizado = new(original.Itens.Skip(1));
        PaginaEmMemoria<LinhaApurada> seguinte = paginador.Paginar(atualizado.Filtrar(filtro).Itens,
            PedidoApos(primeira.Proximo, 3, PaginationDirection.Next), ["v", "c", "DEFERIR", ""]);
        seguinte.Itens.Should().Equal(atualizado.Itens);
        seguinte.Total.Should().Be(2);
    }

    [Fact]
    public void Paginar_LimiteMaiorQueConjunto_RetornaTudoSemPontos()
    {
        ConjuntoApurado conjunto = Criar();
        PaginaEmMemoria<LinhaApurada> pagina = new PaginadorEmMemoria().Paginar(
            conjunto.Itens, new(null, null, 10, PaginationDirection.Next), ["v"]);
        pagina.Itens.Should().Equal(conjunto.Itens);
        pagina.Anterior.Should().BeNull();
        pagina.Proximo.Should().BeNull();
    }

    [Fact]
    public void Paginar_ChaveMalformada_Recusa()
    {
        Action continuar = () => new PaginadorEmMemoria().Paginar(
            Criar().Itens, new(Guid.NewGuid(), "inválida", 1, PaginationDirection.Next), ["v"]);
        continuar.Should().Throw<CursorAnchorMismatchException>();
    }

    [Fact]
    public void Paginar_PrevAtePrimeira_RetornaCadaPaginaSemRepeticao()
    {
        ConjuntoApurado conjunto = Criar();
        PaginadorEmMemoria paginador = new();
        PaginaEmMemoria<LinhaApurada> ultima = paginador.Paginar(conjunto.Itens, new(null, null, 1, PaginationDirection.Prev), ["v"]);
        PaginaEmMemoria<LinhaApurada> meio = Voltar(paginador, conjunto, ultima);
        PaginaEmMemoria<LinhaApurada> primeira = Voltar(paginador, conjunto, meio);
        primeira.Itens.Concat(meio.Itens).Concat(ultima.Itens).Should().Equal(conjunto.Itens);
        primeira.Anterior.Should().BeNull();
    }

    private static PedidoDaPaginaEmMemoria PedidoApos((string SortKey, Guid Id)? marcador, int limite, PaginationDirection direcao)
    {
        (string SortKey, Guid Id) ponto = marcador ?? throw new InvalidOperationException("A página não traz o marcador esperado.");
        return new(ponto.Id, ponto.SortKey, limite, direcao);
    }

    private static PaginaEmMemoria<LinhaApurada> Voltar(PaginadorEmMemoria paginador, ConjuntoApurado conjunto, PaginaEmMemoria<LinhaApurada> pagina) =>
        paginador.Paginar(conjunto.Itens, PedidoApos(pagina.Anterior, 1, PaginationDirection.Prev), ["v"]);

    private static ConjuntoApurado CriarComSugestao() => new(Enumerable.Range(1, 3).Select(numero =>
        LinhaApurada.De(numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [], null))));

    private static ConjuntoApurado Criar() => new(Enumerable.Range(1, 3).Select(numero =>
        LinhaApurada.De(numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno")))));
}

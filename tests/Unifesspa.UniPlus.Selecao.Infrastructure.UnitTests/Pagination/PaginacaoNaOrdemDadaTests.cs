namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Pagination;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

public sealed class PaginacaoNaOrdemDadaTests
{
    private static readonly string[] Forma = ["calculo", "curso", "situacao"];

    // Os identificadores decrescem: a ordem da lista não é a deles.
    private static readonly Linha[] Lista = [.. Enumerable.Range(1, 7).Select(static numero => new Linha(new Guid(100 - numero, 0, 0, new byte[8]), numero))];

    [Theory(DisplayName = "Indo até o fim e voltando até o começo, as páginas trazem cada pessoa uma vez, na ordem dada")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public void PaginarNaOrdem_IdaEVolta_CadaPessoaUmaVez(int limite)
    {
        Numeros(Percorrer(PaginationDirection.Next, limite, Todas)).Should().Equal(1, 2, 3, 4, 5, 6, 7);
        Numeros(Percorrer(PaginationDirection.Prev, limite, Todas).Reverse()).Should().Equal(1, 2, 3, 4, 5, 6, 7);
    }

    [Fact(DisplayName = "Com filtro, a ida e a volta trazem só quem passa nele, e o total conta só essas pessoas")]
    public void PaginarNaOrdem_ComFiltro_SoQuemAparece()
    {
        PaginaEmMemoria<Linha>[] ida = [.. Percorrer(PaginationDirection.Next, 2, Impares)];

        ida.Select(static pagina => pagina.Itens.Select(static linha => linha.Numero)).Should().BeEquivalentTo(
            [[1, 3], new[] { 5, 7 }], static opcoes => opcoes.WithStrictOrdering());
        ida.Should().OnlyContain(static pagina => pagina.Total == 4);
        Numeros(Percorrer(PaginationDirection.Prev, 3, Impares).Reverse()).Should().Equal(1, 3, 5, 7);
    }

    [Fact(DisplayName = "Voltar da segunda página devolve a primeira igual")]
    public void PaginarNaOrdem_VoltarDaSegunda_DevolveAPrimeira()
    {
        PaginaEmMemoria<Linha> primeira = Paginar(Impares, Inicio(PaginationDirection.Next, 2));
        PaginaEmMemoria<Linha> segunda = Paginar(Impares, Continuacao(primeira.Proximo, PaginationDirection.Next, 2));

        Paginar(Impares, Continuacao(segunda.Anterior, PaginationDirection.Prev, 2)).Should().BeEquivalentTo(primeira);
    }

    [Fact(DisplayName = "Se a última pessoa da página deixa de passar no filtro, a seguinte continua de onde parou, sem repetir nem perder ninguém")]
    public void PaginarNaOrdem_PessoaDaContinuacaoSaiDoFiltro_ContinuaDaPosicaoDela()
    {
        PaginaEmMemoria<Linha> primeira = Paginar(Impares, Inicio(PaginationDirection.Next, 2));
        static bool SemATerceira(Linha linha) => Impares(linha) && linha.Numero != 3;

        PaginaEmMemoria<Linha> seguinte = Paginar(SemATerceira, Continuacao(primeira.Proximo, PaginationDirection.Next, 2));

        (Numeros([seguinte]), seguinte.Total).Should().BeEquivalentTo((new[] { 5, 7 }, 3));
        seguinte.Anterior.Should().NotBeNull("a primeira pessoa continua antes desta página");
    }

    [Fact(DisplayName = "Se a primeira pessoa da página deixa de passar no filtro, a anterior termina logo antes dela")]
    public void PaginarNaOrdem_PessoaDaVoltaSaiDoFiltro_TerminaAntesDela()
    {
        PaginaEmMemoria<Linha> ultima = Paginar(Impares, Inicio(PaginationDirection.Prev, 2));

        PaginaEmMemoria<Linha> anterior = Paginar(static linha => Impares(linha) && linha.Numero != 5, Continuacao(ultima.Anterior, PaginationDirection.Prev, 2));

        Numeros([anterior]).Should().Equal(1, 3);
        anterior.Anterior.Should().BeNull();
        anterior.Proximo.Should().NotBeNull("a sétima pessoa continua depois desta página");
    }

    [Fact(DisplayName = "Quem o filtro esconde não cria página anterior nem seguinte")]
    public void PaginarNaOrdem_SoEscondidosNasPontas_SemContinuacao()
    {
        PaginaEmMemoria<Linha> pagina = Paginar(static linha => linha.Numero is 3 or 4, Inicio(PaginationDirection.Next, 2));

        Numeros([pagina]).Should().Equal(3, 4);
        (pagina.Anterior, pagina.Proximo).Should().Be((null, null));
    }

    [Fact(DisplayName = "Quando ninguém passa no filtro, a página é vazia, sem total nem continuação")]
    public void PaginarNaOrdem_NinguemAparece_PaginaVazia()
    {
        PaginaEmMemoria<Linha> pagina = Paginar(static _ => false, Inicio(PaginationDirection.Next, 2));

        pagina.Itens.Should().BeEmpty();
        (pagina.Total, pagina.Anterior, pagina.Proximo).Should().Be((0, null, null));
    }

    [Fact(DisplayName = "A continuação de quem não está na lista completa é recusada")]
    public void PaginarNaOrdem_ContinuacaoForaDaLista_Recusa()
    {
        (string SortKey, Guid Id)? ponto = Paginar(Todas, Inicio(PaginationDirection.Next, 2)).Proximo;

        Recusa(Forma, new(Guid.NewGuid(), ponto?.SortKey, 2, PaginationDirection.Next));
    }

    [Fact(DisplayName = "A continuação de outra consulta, ou sem a chave dela, é recusada")]
    public void PaginarNaOrdem_ContinuacaoDeOutraConsulta_Recusa()
    {
        (string SortKey, Guid Id)? ponto = Paginar(Todas, Inicio(PaginationDirection.Next, 2)).Proximo;

        Recusa(["calculo", "curso", "outra-situacao"], Continuacao(ponto, PaginationDirection.Next, 2));
        Recusa(Forma, new(ponto?.Id, null, 2, PaginationDirection.Next));
    }

    private static bool Todas(Linha linha) => true;

    private static bool Impares(Linha linha) => linha.Numero % 2 == 1;

    private static PedidoDaPaginaEmMemoria Inicio(PaginationDirection sentido, int limite) => new(null, null, limite, sentido);

    private static PedidoDaPaginaEmMemoria Continuacao((string SortKey, Guid Id)? ponto, PaginationDirection sentido, int limite) =>
        ponto is { } dado ? new(dado.Id, dado.SortKey, limite, sentido) : throw new InvalidOperationException("A página não traz a continuação esperada.");

    private static PaginaEmMemoria<Linha> Paginar(Func<Linha, bool> aparece, PedidoDaPaginaEmMemoria pedido) =>
        new PaginadorEmMemoria().PaginarNaOrdem(Lista, aparece, pedido, Forma);

    private static IEnumerable<PaginaEmMemoria<Linha>> Percorrer(PaginationDirection sentido, int limite, Func<Linha, bool> aparece)
    {
        PaginaEmMemoria<Linha> pagina = Paginar(aparece, Inicio(sentido, limite));
        yield return pagina;
        while ((sentido == PaginationDirection.Next ? pagina.Proximo : pagina.Anterior) is { } ponto)
        {
            pagina = Paginar(aparece, Continuacao(ponto, sentido, limite));
            yield return pagina;
        }
    }

    private static int[] Numeros(IEnumerable<PaginaEmMemoria<Linha>> paginas) =>
        [.. paginas.SelectMany(static pagina => pagina.Itens).Select(static linha => linha.Numero)];

    private static void Recusa(string[] forma, PedidoDaPaginaEmMemoria pedido) =>
        FluentActions.Invoking(() => new PaginadorEmMemoria().PaginarNaOrdem(Lista, Todas, pedido, forma)).Should().Throw<CursorAnchorMismatchException>();

    private sealed record Linha(Guid InscricaoId, int Numero) : ILinhaDaInscricao;
}

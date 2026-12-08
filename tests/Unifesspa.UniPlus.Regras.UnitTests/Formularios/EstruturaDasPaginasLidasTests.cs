namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class EstruturaDasPaginasLidasTests
{
    private static readonly DeclaracaoDoFormulario Declaracao = new(true, true);

    [Fact]
    public void ValidarPaginasLidas_TodasLidas_ConfereOConjunto()
    {
        PaginaLidaNaEstrutura pagina = new("DADOS", 0, TipoPaginaFormulario.Secao, null);

        EstruturaFormulario.ValidarPaginasLidas(Declaracao, [pagina])
            .Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Fact]
    public void ValidarPaginasLidas_PaginaRecusada_ConfereCadaPaginaSemConcluirOConjunto()
    {
        PaginaLidaNaEstrutura pagina = new("DADOS", 0, TipoPaginaFormulario.Secao, null);
        PaginaLidaNaEstrutura repetida = new("DADOS", 2, TipoPaginaFormulario.Secao, null);

        EstruturaFormulario.ValidarPaginasLidas(Declaracao, [pagina, new(null, null, null, null), repetida])
            .Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(("paginas[2].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado));
    }
}

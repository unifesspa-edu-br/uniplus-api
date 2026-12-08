namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class PaginasSemListaTests
{
    [Fact]
    public void SemListaDePaginas_QualquerSecao_AdiaAConferencia()
    {
        PaginasNaoMontadas paginas = PaginasNaoMontadas.SemListaDePaginas;

        paginas.Codigos.Should().BeEmpty();
        paginas.HaPaginaSemCodigoConhecido.Should().BeTrue();
        paginas.AdiaASecao("SECAO").Should().BeTrue();
    }
}

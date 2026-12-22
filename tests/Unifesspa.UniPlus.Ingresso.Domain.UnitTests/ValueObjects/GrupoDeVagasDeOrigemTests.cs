namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;

public sealed class GrupoDeVagasDeOrigemTests
{
    [Fact]
    public void Criar_OfertaNula_Recusa()
    {
        Action criar = () => _ = new GrupoDeVagasDeOrigem(Guid.NewGuid(), null!, new ModalidadeDaConvocacao("GERAL", "Ampla concorrência"));
        criar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("oferta");
    }

    [Fact]
    public void Criar_ModalidadeNula_Recusa()
    {
        Action criar = () => _ = new GrupoDeVagasDeOrigem(Guid.NewGuid(), new CopiaDaOfertaDeCursoDeTeste().Construir(), null!);
        criar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("modalidade");
    }

    [Fact]
    public void Criar_ModalidadeValida_CopiaParaNovoDono()
    {
        var modalidade = new ModalidadeDaConvocacao("GERAL", "Ampla concorrência");
        var grupo = new GrupoDeVagasDeOrigem(Guid.NewGuid(), new CopiaDaOfertaDeCursoDeTeste().Construir(), modalidade);

        grupo.Modalidade.Should().NotBeSameAs(modalidade);
        grupo.Modalidade.Codigo.Should().Be(modalidade.Codigo);
        grupo.Modalidade.Nome.Should().Be(modalidade.Nome);
    }
}

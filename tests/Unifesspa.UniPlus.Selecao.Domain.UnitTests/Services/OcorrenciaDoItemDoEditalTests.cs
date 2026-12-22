namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OcorrenciaDoItemDoEditalTests
{
    [Fact]
    public void Criar_IdentidadeValida_PreservaValores()
    {
        Guid processo = Guid.NewGuid();
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(processo, "item", 1);
        ocorrencia.ProcessoSeletivoId.Should().Be(processo);
        ocorrencia.ItemDoEdital.Should().Be("item");
        ocorrencia.CicloDoItem.Should().Be(1);
    }

    [Fact]
    public void Criar_IdentidadeInvalida_Recusa()
    {
        Action processo = () => OcorrenciaDoItemDoEdital.Criar(Guid.Empty, "item", 1);
        Action item = () => OcorrenciaDoItemDoEdital.Criar(Guid.NewGuid(), " ", 1);
        Action ciclo = () => OcorrenciaDoItemDoEdital.Criar(Guid.NewGuid(), "item", 0);
        processo.Should().Throw<ArgumentException>();
        item.Should().Throw<ArgumentException>();
        ciclo.Should().Throw<ArgumentOutOfRangeException>();
    }
}

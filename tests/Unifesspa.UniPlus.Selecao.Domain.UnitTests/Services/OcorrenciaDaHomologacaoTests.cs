namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OcorrenciaDaHomologacaoTests
{
    [Fact]
    public void Criar_IdentidadeValida_PreservaValores()
    {
        Guid processo = Guid.NewGuid();
        OcorrenciaDaHomologacao ocorrencia = OcorrenciaDaHomologacao.Criar(processo, "item", 1);
        ocorrencia.ProcessoSeletivoId.Should().Be(processo);
        ocorrencia.ItemDoEdital.Should().Be("item");
        ocorrencia.CicloDoItem.Should().Be(1);
    }

    [Fact]
    public void Criar_IdentidadeInvalida_Recusa()
    {
        Action processo = () => OcorrenciaDaHomologacao.Criar(Guid.Empty, "item", 1);
        Action item = () => OcorrenciaDaHomologacao.Criar(Guid.NewGuid(), " ", 1);
        Action ciclo = () => OcorrenciaDaHomologacao.Criar(Guid.NewGuid(), "item", 0);
        processo.Should().Throw<ArgumentException>();
        item.Should().Throw<ArgumentException>();
        ciclo.Should().Throw<ArgumentOutOfRangeException>();
    }
}

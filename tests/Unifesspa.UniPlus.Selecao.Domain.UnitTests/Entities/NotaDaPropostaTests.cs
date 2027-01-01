namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class NotaDaPropostaTests
{
    [Fact]
    public void Criar_NotaComQuatroCasas_GuardaOValor()
    {
        Guid propostaId = Guid.NewGuid();
        NotaDaProposta nota = NotaDaProposta.Criar(propostaId, "2025", new(AreaDoEnem.Redacao, 999.1234m, SituacaoDaProvaNoEnem.Presente));
        (nota.PropostaId, nota.EdicaoCodigo, nota.AreaCodigo, nota.Nota).Should().Be((propostaId, "2025", AreaDoEnem.Redacao, 999.1234m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void Criar_NotaNasBordasDaFaixa_GuardaOValor(decimal valor)
    {
        NotaDaProposta nota = NotaDaProposta.Criar(Guid.NewGuid(), "2025", new(AreaDoEnem.Redacao, valor, SituacaoDaProvaNoEnem.Presente));
        nota.Nota.Should().Be(valor);
    }

    [Theory]
    [InlineData(-0.0001)]
    [InlineData(1000.0001)]
    [InlineData(500.00001)]
    public void Criar_NotaForaDaFaixaOuPrecisao_Recusa(decimal valor) =>
        FluentActions.Invoking(() => NotaDaProposta.Criar(Guid.NewGuid(), "2025", new(AreaDoEnem.Redacao, valor, SituacaoDaProvaNoEnem.Presente)))
            .Should().Throw<ArgumentException>();

    [Fact]
    public void Criar_ProvaAusenteComNotaDiferenteDeZero_Recusa() =>
        FluentActions.Invoking(() => NotaDaProposta.Criar(Guid.NewGuid(), "2025", new(AreaDoEnem.Redacao, 1m, SituacaoDaProvaNoEnem.Ausente)))
            .Should().Throw<ArgumentException>();
}

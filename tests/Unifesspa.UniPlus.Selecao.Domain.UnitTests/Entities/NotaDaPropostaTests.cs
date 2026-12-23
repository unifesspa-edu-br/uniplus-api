namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class NotaDaPropostaTests
{
    private static readonly EdicaoDoEnemDaNota Edicao = EdicaoDoEnemDaNota.De("2025");

    private static NotaDaProposta Criar(decimal nota, SituacaoDaProvaNoEnem situacao = SituacaoDaProvaNoEnem.Presente,
        string area = AreaDoEnem.Matematica) => NotaDaProposta.Criar(Guid.CreateVersion7(), Edicao, new(area, nota, situacao));

    [Theory]
    [InlineData("0")]
    [InlineData("1000")]
    [InlineData("960.0000")]
    public void Criar_NotaNaFaixa_GuardaAEdicaoAAreaEANota(string valor)
    {
        decimal informada = decimal.Parse(valor, CultureInfo.InvariantCulture);
        var propostaId = Guid.CreateVersion7();

        NotaDaProposta nota = NotaDaProposta.Criar(propostaId, Edicao, new(AreaDoEnem.Redacao, informada, SituacaoDaProvaNoEnem.Presente));

        (nota.PropostaId, nota.EdicaoCodigo, nota.AreaCodigo, nota.Nota, nota.Situacao)
            .Should().Be((propostaId, "2025", AreaDoEnem.Redacao, informada, SituacaoDaProvaNoEnem.Presente));
    }

    [Fact]
    public void Criar_ProvaAusenteComNotaZero_Aceita() =>
        Criar(0, SituacaoDaProvaNoEnem.Ausente).Situacao.Should().Be(SituacaoDaProvaNoEnem.Ausente);

    [Theory]
    [InlineData("-0.001", SituacaoDaProvaNoEnem.Presente, AreaDoEnem.Matematica)]
    [InlineData("1000.001", SituacaoDaProvaNoEnem.Presente, AreaDoEnem.Matematica)]
    [InlineData("960.0001", SituacaoDaProvaNoEnem.Presente, AreaDoEnem.Matematica)]
    [InlineData("700", (SituacaoDaProvaNoEnem)0, AreaDoEnem.Matematica)]
    [InlineData("0.001", SituacaoDaProvaNoEnem.Ausente, AreaDoEnem.Matematica)]
    [InlineData("700", SituacaoDaProvaNoEnem.Presente, "FILOSOFIA")]
    public void Criar_NotaImpossivel_Lanca(string valor, SituacaoDaProvaNoEnem situacao, string area) =>
        FluentActions.Invoking(() => Criar(decimal.Parse(valor, CultureInfo.InvariantCulture), situacao, area))
            .Should().Throw<ArgumentException>();

    [Fact]
    public void Criar_SemProposta_Lanca() =>
        FluentActions.Invoking(() => NotaDaProposta.Criar(Guid.Empty, Edicao, new(AreaDoEnem.Redacao, 700, SituacaoDaProvaNoEnem.Presente)))
            .Should().Throw<ArgumentOutOfRangeException>();
}

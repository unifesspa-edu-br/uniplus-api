namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class BordasDaFaixaDeIntegrantesTests
{
    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(0, 1, false)]
    [InlineData(-1, 1, false)]
    [InlineData(2, 1, false)]
    public void Criar_LimitesDaFaixa_ConfereBordas(int minimo, int maximo, bool valido)
    {
        var declaracao = new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0,
            new(null, null, null, null, null), new(minimo, maximo), false);
        RegraDeDeliberacao.Criar(declaracao).IsSuccess.Should().Be(valido);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Criar_FaixaComCampoDeVotacao_Recusa(int campo)
    {
        var votacao = new DeclaracaoDaVotacao(campo == 0 ? 1 : null, campo == 1 ? "valor" : null,
            campo == 2 ? "valor" : null, campo == 3 ? "valor" : null, campo == 4 ? "valor" : null);
        var declaracao = new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, votacao, new(1, 2));
        RegraDeDeliberacao.Criar(declaracao).Errors.Should().Contain(e => e.Error.Code == "Banca.FaixaExigeAtoIndividualSemVotacao");
    }

    [Fact]
    public void Criar_SemIntegrantesNemFaixa_Recusa() =>
        RegraDeDeliberacao.Criar(new(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, new(null, null, null, null, null)))
            .IsSuccess.Should().BeFalse();

    [Fact]
    public void Criar_ExatosSemFaixa_Aceita() =>
        RegraDeDeliberacao.Criar(new(ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null)))
            .IsSuccess.Should().BeTrue();

    [Fact]
    public void Criar_FaixaEmModoColegiado_Recusa() =>
        RegraDeDeliberacao.Criar(new(ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), null, 0,
            new(null, null, null, null, null), new(1, 2)))
            .Errors.Should().Contain(e => e.Error.Code == "Banca.FaixaExigeAtoIndividualSemVotacao");
}

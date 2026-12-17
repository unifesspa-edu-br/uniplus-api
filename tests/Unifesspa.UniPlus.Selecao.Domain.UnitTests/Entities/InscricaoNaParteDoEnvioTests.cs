namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class InscricaoNaParteDoEnvioTests
{
    [Fact]
    public void Registrar_DadosValidos_ConservaOsDados()
    {
        Guid geracaoId = Guid.NewGuid();
        Guid inscricaoId = Guid.NewGuid();
        InscricaoNaParteDoEnvio inscricao = InscricaoNaParteDoEnvio.Registrar(geracaoId, inscricaoId, 2);
        inscricao.GeracaoDeEnvioId.Should().Be(geracaoId);
        inscricao.InscricaoId.Should().Be(inscricaoId);
        inscricao.NumeroDaParte.Should().Be(2);
    }

    [Fact]
    public void Registrar_GeracaoVazia_Recusa() =>
        ((Action)(() => InscricaoNaParteDoEnvio.Registrar(Guid.Empty, Guid.NewGuid(), 1))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Registrar_InscricaoVazia_Recusa() =>
        ((Action)(() => InscricaoNaParteDoEnvio.Registrar(Guid.NewGuid(), Guid.Empty, 1))).Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Registrar_NumeroDaParteMenorQueUm_Recusa(int numeroDaParte) =>
        ((Action)(() => InscricaoNaParteDoEnvio.Registrar(Guid.NewGuid(), Guid.NewGuid(), numeroDaParte))).Should().Throw<ArgumentOutOfRangeException>();
}

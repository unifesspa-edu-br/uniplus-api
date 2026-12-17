namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecebimentoDeParteDoEnvioTests
{
    [Fact]
    public void Registrar_DadosValidos_ConservaOsDados()
    {
        Guid geracaoId = Guid.NewGuid();
        Guid importacaoId = Guid.NewGuid();
        AutoriaDoRegistro autoria = new("conta-ficticia", "Pessoa fictícia", DateTimeOffset.UnixEpoch);
        RecebimentoDeParteDoEnvio recebimento = RecebimentoDeParteDoEnvio.Registrar(geracaoId, 2, importacaoId, autoria);
        recebimento.Id.Should().NotBeEmpty();
        recebimento.Id.Version.Should().Be(7);
        recebimento.GeracaoDeEnvioId.Should().Be(geracaoId);
        recebimento.NumeroDaParte.Should().Be(2);
        recebimento.ImportacaoId.Should().Be(importacaoId);
        recebimento.RecebidoPor.Should().Be(autoria.RegistradoPor);
        recebimento.RecebidoPorNome.Should().Be(autoria.RegistradoPorNome);
        recebimento.RecebidoEm.Should().Be(autoria.RegistradoEm);
    }

    [Fact]
    public void Registrar_NomeVazio_ConservaNomeNulo() =>
        RecebimentoDeParteDoEnvio.Registrar(Guid.NewGuid(), 1, Guid.NewGuid(), new("conta-ficticia", " ", DateTimeOffset.UnixEpoch))
            .RecebidoPorNome.Should().BeNull();

    [Fact]
    public void Registrar_GeracaoVazia_Recusa() =>
        ((Action)(() => RecebimentoDeParteDoEnvio.Registrar(Guid.Empty, 1, Guid.NewGuid(), Autoria()))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Registrar_ImportacaoVazia_Recusa() =>
        ((Action)(() => RecebimentoDeParteDoEnvio.Registrar(Guid.NewGuid(), 1, Guid.Empty, Autoria()))).Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Registrar_ParteMenorQueUm_Recusa(int parte) =>
        ((Action)(() => RecebimentoDeParteDoEnvio.Registrar(Guid.NewGuid(), parte, Guid.NewGuid(), Autoria()))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Registrar_AutoriaNula_Recusa() =>
        ((Action)(() => RecebimentoDeParteDoEnvio.Registrar(Guid.NewGuid(), 1, Guid.NewGuid(), null!))).Should().Throw<ArgumentNullException>();

    private static AutoriaDoRegistro Autoria() => new("conta-ficticia", null, DateTimeOffset.UnixEpoch);
}

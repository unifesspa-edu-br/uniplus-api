namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

public sealed class PrimeiroDiaPermitidoTests
{
    [Fact]
    public void DepoisDoEnvio_FimNoUltimoMinutoDoDiaEmBelem_EODiaSeguinteDeBelem()
    {
        // 23h59 de 02/02 em Belém já é 03/02 em UTC.
        SessaoAgendadaBuilder.PrimeiroDiaDepoisDe(InstanteEmBelem.Em(2027, 2, 2, 23, 59).ToUniversalTime())
            .Dia.Should().Be(new DateOnly(2027, 2, 3));
    }

    [Fact]
    public void DepoisDoEnvio_FimNaMeiaNoiteDeBelem_ContaODiaQueComeca() =>
        SessaoAgendadaBuilder.PrimeiroDiaDepoisDe(InstanteEmBelem.Em(2027, 2, 2)).Dia.Should().Be(new DateOnly(2027, 2, 3));

    [Fact]
    public void Admite_MeiaNoiteDeBelemDoPrimeiroDia_Aceita() =>
        SessaoAgendadaBuilder.PrimeiroDia.Admite(InstanteEmBelem.Em(2027, 2, 3).ToUniversalTime()).Should().BeTrue();

    [Fact]
    public void Admite_UmMicrossegundoAntesDaMeiaNoiteDeBelem_Recusa() =>
        SessaoAgendadaBuilder.PrimeiroDia.Admite(InstanteEmBelem.Em(2027, 2, 3).AddMicroseconds(-1).ToUniversalTime()).Should().BeFalse();

    [Fact]
    public void Inicio_PrimeiroDiaEmBelem_DevolveMeiaNoiteNoFuso() =>
        SessaoAgendadaBuilder.PrimeiroDia.Inicio.Should().Be(InstanteEmBelem.Em(2027, 2, 3).ToUniversalTime());
}

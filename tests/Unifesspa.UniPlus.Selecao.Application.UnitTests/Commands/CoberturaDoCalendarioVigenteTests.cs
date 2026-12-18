namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CoberturaDoCalendarioVigenteTests
{
    [Fact]
    public void Traduzir_ComCobertura_CopiaIntervalo()
    {
        var inicio = new DateOnly(2026, 1, 1);
        var fim = new DateOnly(2026, 12, 31);
        var vigente = new CalendarioVigenteView(Guid.NewGuid(), "2026",
            [new DiaNaoUtilView(inicio, "NACIONAL", null, null, null, null)], new CoberturaDoCalendarioView(inicio, fim));
        Result<CalendarioDiasUteisCongelado?> resultado = LeituraDoCalendarioVigente.Traduzir(vigente);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Cobertura!.Inicio.Should().Be(inicio);
        resultado.Value.Cobertura.Fim.Should().Be(fim);
    }

    [Fact]
    public void Traduzir_SemCobertura_Recusa()
    {
        var vigente = new CalendarioVigenteView(Guid.NewGuid(), "2026", [], null);
        LeituraDoCalendarioVigente.Traduzir(vigente).Error!.Code.Should().Be(LeituraDoCalendarioVigente.CoberturaNaoDeclarada);
    }

    [Fact]
    public void Traduzir_SemVigente_DevolveSucessoNulo()
    {
        Result<CalendarioDiasUteisCongelado?> resultado = LeituraDoCalendarioVigente.Traduzir(null);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeNull();
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CoberturaDoCalendarioCongeladaTests
{
    [Fact]
    public void Criar_InicioDepoisDoFim_Recusa() =>
        CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1))
            .Error!.Code.Should().Be(CalendarioDiasUteisCongeladoErrorCodes.CoberturaInvertida);

    [Theory]
    [InlineData(2025, 12, 31, false)]
    [InlineData(2026, 1, 1, true)]
    [InlineData(2026, 12, 31, true)]
    [InlineData(2027, 1, 1, false)]
    public void Criar_DiaNaFronteira_ConfereCobertura(int ano, int mes, int dia, bool aceito)
    {
        DateOnly data = new(ano, mes, dia);
        CoberturaDeTeste.Para2026.Contem(data).Should().Be(aceito);
        Result<CalendarioDiasUteisCongelado> resultado = CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "2026", CoberturaDeTeste.Para2026,
            [DiaNaoUtilCongelado.Criar(data, "NACIONAL", null, null, null).Value!]);
        resultado.IsSuccess.Should().Be(aceito);
        if (!aceito)
        {
            resultado.Error!.Code.Should().Be(CalendarioDiasUteisCongeladoErrorCodes.DiaForaDaCobertura);
        }
    }

    [Fact]
    public void Criar_CoberturaAusente_AceitaHistorico()
    {
        Result<CalendarioDiasUteisCongelado> resultado = CalendarioDiasUteisCongelado.Criar(Guid.NewGuid(), "2026", null,
            [DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, 1), "NACIONAL", null, null, null).Value!]);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Cobertura.Should().BeNull();
    }
}

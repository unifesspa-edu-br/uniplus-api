namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CoberturaComFusoNaContagemTests
{
    [Theory]
    [InlineData(2027, true)]
    [InlineData(2026, false)]
    public void Calcular_DataUtcDiferenteDaLocal_UsaDataLocal(int ano, bool aceita)
    {
        CoberturaDoCalendarioCongelada cobertura = CoberturaDoCalendarioCongelada.Criar(new(2026, 1, 1), new(2026, 12, 31)).Value!;
        DiasUteisDaLocalidade dias = DadosDoPrazo.DiasComCobertura(cobertura, TimeZoneInfo.FindSystemTimeZoneById("America/Belem"));
        Result<PeriodoDoPrazoDeRecurso> resultado = ContagemDoPrazoDeRecurso.Calcular(new(ano, 1, 1, 1, 0, 0, TimeSpan.Zero), ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial, new(1, UnidadePrazo.Horas), dias);
        Assert.Equal(aceita, resultado.IsSuccess);
        if (!aceita)
        {
            CoberturaNaContagemTests.Recusado(resultado);
        }
    }
}

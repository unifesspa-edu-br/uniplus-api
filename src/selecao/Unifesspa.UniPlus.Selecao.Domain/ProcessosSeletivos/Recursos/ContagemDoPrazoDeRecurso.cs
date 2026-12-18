namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Calcula os limites do prazo de recurso a partir da divulgação.</summary>
public static class ContagemDoPrazoDeRecurso
{
    /// <summary>Calcula a admissão imediata, o início da contagem e o fim exclusivo.</summary>
    /// <remarks>
    /// Quem declara a configuração deve limitar o valor do prazo; quem recebe a configuração
    /// deve oferecer uma recusa amigável para valores fora do limite.
    /// Um prazo que ultrapasse o calendário representável provoca <see cref="ArgumentOutOfRangeException"/>.
    /// Quando a contagem converte a duração em unidades de tempo, um valor que ultrapasse o intervalo
    /// de inteiros longos provoca <see cref="OverflowException"/>. Nem toda convenção faz essa conversão.
    /// </remarks>
    public static PeriodoDoPrazoDeRecurso Calcular(DateTimeOffset divulgacao, ConvencaoDeContagemDoPrazo convencao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentNullException.ThrowIfNull(dias);
        Validar(convencao, prazo);
        divulgacao = divulgacao.TruncadoEmMicrossegundos();
        return convencao switch
        {
            ConvencaoDeContagemDoPrazo.ExcluiDiaInicial => ExcluirDiaInicial(divulgacao, prazo, dias),
            ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial => ContarDesdeEvento(divulgacao, prazo, dias),
            _ => AvancarDataUtil(divulgacao, prazo, dias),
        };
    }

    private static PeriodoDoPrazoDeRecurso ExcluirDiaInicial(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        DateOnly data = DatasUteisContadas.Proxima(DiaCivilNoFuso.Data(divulgacao, dias.Fuso), dias);
        DateTimeOffset inicio = DiaCivilNoFuso.MeiaNoite(data, dias.Fuso);
        DateTimeOffset fim = prazo.Unidade == UnidadePrazo.DiasUteis
            ? DatasUteisContadas.IncluirInicio(inicio, prazo.Valor, dias)
            : HorasUteisConsumidas.Calcular(inicio, prazo, dias);
        return new PeriodoDoPrazoDeRecurso(divulgacao, inicio, fim);
    }

    private static PeriodoDoPrazoDeRecurso ContarDesdeEvento(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias) =>
        new(divulgacao, divulgacao, HorasUteisConsumidas.Calcular(divulgacao, prazo, dias));

    private static PeriodoDoPrazoDeRecurso AvancarDataUtil(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        if (prazo.Unidade == UnidadePrazo.Horas)
        {
            return ContarDesdeEvento(divulgacao, prazo, dias);
        }

        DateTimeOffset inicio = DatasUteisContadas.AjustarInicio(divulgacao, dias);
        return new PeriodoDoPrazoDeRecurso(divulgacao, inicio, DatasUteisContadas.Avancar(inicio, prazo.Valor, dias));
    }

    private static void Validar(ConvencaoDeContagemDoPrazo convencao, PrazoDoRecurso prazo)
    {
        if (convencao is not (ConvencaoDeContagemDoPrazo.ExcluiDiaInicial or ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial or ConvencaoDeContagemDoPrazo.AvancaDataUtil))
        {
            throw new ArgumentOutOfRangeException(nameof(convencao));
        }
        if (prazo.Unidade is not (UnidadePrazo.Horas or UnidadePrazo.DiasUteis) || prazo.Valor <= 0 ||
            (prazo.Unidade == UnidadePrazo.DiasUteis && decimal.Truncate(prazo.Valor) != prazo.Valor))
        {
            throw new ArgumentOutOfRangeException(nameof(prazo));
        }
    }
}

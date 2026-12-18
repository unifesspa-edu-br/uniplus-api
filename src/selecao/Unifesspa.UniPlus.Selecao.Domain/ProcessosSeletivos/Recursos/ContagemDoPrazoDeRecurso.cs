namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Calcula os limites do prazo de recurso a partir da divulgação.</summary>
public static class ContagemDoPrazoDeRecurso
{
    /// <summary>Calcula a admissão imediata, o início da contagem e o fim exclusivo.</summary>
    /// <remarks>
    /// Um prazo que ultrapasse o calendário representável provoca <see cref="ArgumentOutOfRangeException"/>.
    /// A recusa amigável de valor fora do limite pertence à validação da configuração do prazo, que é anterior a este cálculo.
    /// </remarks>
    public static Result<PeriodoDoPrazoDeRecurso> Calcular(DateTimeOffset divulgacao, ConvencaoDeContagemDoPrazo convencao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentNullException.ThrowIfNull(dias);
        Validar(convencao, prazo);
        divulgacao = divulgacao.TruncadoEmMicrossegundos();
        if (dias.Situacao(dias.Fuso.DiaCivilDe(divulgacao)) == SituacaoDaData.ForaDaCobertura || !dias.Comporta(prazo))
        {
            return SemCobertura();
        }
        PeriodoDoPrazoDeRecurso? periodo = Contar(divulgacao, convencao, prazo, dias);
        return periodo is null ? SemCobertura() : Result<PeriodoDoPrazoDeRecurso>.Success(periodo.Value);
    }

    private static PeriodoDoPrazoDeRecurso? Contar(DateTimeOffset divulgacao, ConvencaoDeContagemDoPrazo convencao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias) =>
        convencao switch
        {
            ConvencaoDeContagemDoPrazo.ExcluiDiaInicial => ExcluirDiaInicial(divulgacao, prazo, dias),
            ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial => ContarDesdeEvento(divulgacao, prazo, dias),
            _ => AvancarDataUtil(divulgacao, prazo, dias),
        };

    private static Result<PeriodoDoPrazoDeRecurso> SemCobertura() => Result<PeriodoDoPrazoDeRecurso>.Failure(
        new DomainError(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura, "O calendário da versão que rege o resultado não cobre todo o prazo de recurso. Atualize o calendário e retifique o edital antes de divulgar."));

    private static PeriodoDoPrazoDeRecurso? ExcluirDiaInicial(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        DateOnly? data = DatasUteisContadas.Proxima(dias.Fuso.DiaCivilDe(divulgacao), dias);
        if (data is null)
        {
            return null;
        }
        DateTimeOffset inicio = DiaCivilNoFuso.MeiaNoite(data.Value, dias.Fuso);
        DateTimeOffset? fim = prazo.Unidade == UnidadePrazo.DiasUteis
            ? DatasUteisContadas.FimDoUltimoDiaContado(inicio, prazo.Valor, dias)
            : HorasUteisConsumidas.Calcular(inicio, prazo, dias);
        return fim is null ? null : new PeriodoDoPrazoDeRecurso(divulgacao, inicio, fim.Value);
    }

    private static PeriodoDoPrazoDeRecurso? ContarDesdeEvento(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        DateTimeOffset? fim = HorasUteisConsumidas.Calcular(divulgacao, prazo, dias);
        return fim is null ? null : new(divulgacao, divulgacao, fim.Value);
    }

    private static PeriodoDoPrazoDeRecurso? AvancarDataUtil(DateTimeOffset divulgacao, PrazoDoRecurso prazo, DiasUteisDaLocalidade dias)
    {
        if (prazo.Unidade == UnidadePrazo.Horas)
        {
            return ContarDesdeEvento(divulgacao, prazo, dias);
        }

        DateTimeOffset? inicio = DatasUteisContadas.AjustarInicio(divulgacao, dias);
        DateTimeOffset? fim = DatasUteisContadas.Avancar(divulgacao, prazo.Valor, dias);
        return inicio is null || fim is null ? null : new PeriodoDoPrazoDeRecurso(divulgacao, inicio.Value, fim.Value);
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

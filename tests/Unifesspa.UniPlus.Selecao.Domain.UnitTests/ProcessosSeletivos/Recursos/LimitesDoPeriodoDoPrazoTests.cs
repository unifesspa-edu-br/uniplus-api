namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class LimitesDoPeriodoDoPrazoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static PeriodoDoPrazoDeRecurso Periodo() => new(Inicio, Inicio.AddHours(1), Inicio.AddHours(2));

    [Fact] public void Admite_InicioDaAdmissao_Aceita() => Assert.True(Periodo().Admite(Inicio));
    [Fact] public void Admite_MicrossegundoAnterior_Recusa() => Assert.False(Periodo().Admite(Inicio.AddTicks(-10)));
    [Fact] public void Admite_UltimoMicrossegundo_Aceita() => Assert.True(Periodo().Admite(Inicio.AddHours(2).AddTicks(-10)));
    [Fact] public void Admite_FimExclusivo_Recusa() => Assert.False(Periodo().Admite(Inicio.AddHours(2)));
    [Fact] public void Criar_InicioDaContagemAntesDaAdmissao_Recusa() => Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodoDoPrazoDeRecurso(Inicio, Inicio.AddTicks(-10), Inicio.AddHours(1)));
    [Fact] public void Criar_FimIgualAoInicioDaContagem_Recusa() => Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodoDoPrazoDeRecurso(Inicio, Inicio, Inicio));
    [Fact] public void Admite_EntreInicioDaAdmissaoEInicioDaContagem_Aceita() => Assert.True(Periodo().Admite(Inicio.AddMinutes(30)));
    [Fact] public void Criar_FimAnteriorAoInicioDaContagem_Recusa() => Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodoDoPrazoDeRecurso(Inicio, Inicio.AddHours(1), Inicio.AddMinutes(30)));
    [Fact] public void Criar_ContagemEFimDistintosQueIgualamAoTruncar_Recusa() => Assert.Throws<ArgumentOutOfRangeException>(() => new PeriodoDoPrazoDeRecurso(Inicio, Inicio.AddTicks(1), Inicio.AddTicks(9)));

    [Fact]
    public void Criar_LimitesComFracaoDeMicrossegundo_TruncaOsTresLimites()
    {
        PeriodoDoPrazoDeRecurso periodo = new(Inicio.AddTicks(9), Inicio.AddHours(1).AddTicks(9), Inicio.AddHours(2).AddTicks(9));
        Assert.Equal(Inicio, periodo.InicioDaAdmissao);
        Assert.Equal(Inicio.AddHours(1), periodo.InicioDaContagem);
        Assert.Equal(Inicio.AddHours(2), periodo.FimExclusivo);
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PeriodoDaSubstituicao
{
    public DateTimeOffset Inicio { get; }
    public DateTimeOffset Fim { get; }
    public bool EstaVazio => Inicio == Fim;

    private PeriodoDaSubstituicao(DateTimeOffset inicio, DateTimeOffset fim) => (Inicio, Fim) = (inicio, fim);

    public static PeriodoDaSubstituicao Criar(DateTimeOffset inicio, DateTimeOffset fim)
    {
        inicio = JanelaDeTempo.EmUtc(inicio)!.Value;
        fim = JanelaDeTempo.EmUtc(fim)!.Value;
        if (!EhValido(inicio, fim))
        {
            throw new ArgumentException("O fim deve ser posterior ao início.", nameof(fim));
        }
        return new PeriodoDaSubstituicao(inicio, fim);
    }

    internal static bool EhValido(DateTimeOffset inicio, DateTimeOffset fim) =>
        JanelaDeTempo.EmUtc(fim) > JanelaDeTempo.EmUtc(inicio);

    internal static PeriodoDaSubstituicao Reconstituir(DateTimeOffset inicio, DateTimeOffset fim) => new(inicio, fim);

    public bool Sobrepoe(PeriodoDaSubstituicao outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return !EstaVazio && !outro.EstaVazio && Inicio < outro.Fim && outro.Inicio < Fim;
    }

    public bool EstaDentroDe(DateTimeOffset vigenteDe, DateTimeOffset? vigenteAte) =>
        vigenteDe <= Inicio && (vigenteAte is null || Fim <= vigenteAte);

    public bool TemEfeitoApos(DateTimeOffset instante) => instante < Fim && !EstaVazio;

    public PeriodoDaSubstituicao AnteciparFim(DateTimeOffset instanteDaOperacao)
    {
        instanteDaOperacao = JanelaDeTempo.EmUtc(instanteDaOperacao)!.Value;
        DateTimeOffset novoFim = instanteDaOperacao < Inicio ? Inicio : instanteDaOperacao;
        if (!TemEfeitoApos(instanteDaOperacao))
        {
            throw new ArgumentException("O novo fim deve ser anterior ao fim atual.", nameof(instanteDaOperacao));
        }
        return new PeriodoDaSubstituicao(Inicio, novoFim);
    }
}

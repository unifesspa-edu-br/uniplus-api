namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

/// <summary>Um relógio em que cada leitura devolve o instante seguinte, e o último se repete.</summary>
internal sealed class RelogioDeInstantes(params DateTimeOffset[] instantes) : TimeProvider
{
    private int _lidos;

    public override DateTimeOffset GetUtcNow() => instantes[Math.Min(_lidos++, instantes.Length - 1)];
}

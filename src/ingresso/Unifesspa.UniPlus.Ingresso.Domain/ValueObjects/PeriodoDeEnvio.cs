namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

using Errors;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Período em que a pessoa convocada envia o que a chamada pede.</summary>
public sealed record PeriodoDeEnvio
{
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset Fim { get; private set; }

    private PeriodoDeEnvio() { }

    private PeriodoDeEnvio(DateTimeOffset inicio, DateTimeOffset fim)
    {
        Inicio = inicio;
        Fim = fim;
    }

    /// <summary>Cópia para a chamada que passa a guardá-lo: a instância gravada pertence a uma só.</summary>
    internal PeriodoDeEnvio ParaNovoDono() => new(Inicio, Fim);

    public static Result<PeriodoDeEnvio> Criar(DateTimeOffset inicio, DateTimeOffset fim)
    {
        // O banco guarda até o microssegundo: comparar antes de truncar aceitaria um período que ele recusa.
        DateTimeOffset inicioGravado = inicio.ToUniversalTime().TruncadoEmMicrossegundos();
        DateTimeOffset fimGravado = fim.ToUniversalTime().TruncadoEmMicrossegundos();

        return fimGravado > inicioGravado
            ? Result<PeriodoDeEnvio>.Success(new PeriodoDeEnvio(inicioGravado, fimGravado))
            : Result<PeriodoDeEnvio>.Failure(new DomainError(
                ChamadaErrorCodes.PeriodoInvalido, "O fim do período de envio precisa ser posterior ao início."));
    }
}

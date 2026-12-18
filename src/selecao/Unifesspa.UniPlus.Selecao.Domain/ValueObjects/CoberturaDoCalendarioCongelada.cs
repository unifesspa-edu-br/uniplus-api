namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Intervalo inclusivo copiado do calendário vigente.</summary>
public sealed record CoberturaDoCalendarioCongelada
{
    private CoberturaDoCalendarioCongelada(DateOnly inicio, DateOnly fim)
    {
        Inicio = inicio;
        Fim = fim;
    }

    public DateOnly Inicio { get; }

    public DateOnly Fim { get; }

    public static Result<CoberturaDoCalendarioCongelada> Criar(DateOnly inicio, DateOnly fim) =>
        inicio > fim
            ? Result<CoberturaDoCalendarioCongelada>.Failure(new DomainError(CalendarioDiasUteisCongeladoErrorCodes.CoberturaInvertida, "O último dia coberto deve ser igual ou posterior ao primeiro dia coberto."))
            : Result<CoberturaDoCalendarioCongelada>.Success(new CoberturaDoCalendarioCongelada(inicio, fim));

    public bool Contem(DateOnly data) => data >= Inicio && data <= Fim;
}

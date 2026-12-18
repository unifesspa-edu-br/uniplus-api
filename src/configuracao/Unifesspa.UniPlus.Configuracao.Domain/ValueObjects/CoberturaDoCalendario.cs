namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class CoberturaDoCalendario
{
    private static readonly DomainError CoberturaNaoDeclarada = new(
        CalendarioDiasUteisErrorCodes.CoberturaNaoDeclarada,
        "Este calendário não declara o período que cobre. Cadastre um novo calendário com a cobertura e marque-o como vigente.");

    private CoberturaDoCalendario(DateOnly inicio, DateOnly fim) => (Inicio, Fim) = (inicio, fim);

    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }

    public static Result<CoberturaDoCalendario> Conferir(DateOnly? inicio, DateOnly? fim)
    {
        List<FieldError> recusas = [];
        AdicionarRecusaSeAusente(recusas, inicio, "inicioDaCobertura", "Informe o primeiro dia coberto pelo calendário.");
        AdicionarRecusaSeAusente(recusas, fim, "fimDaCobertura", "Informe o último dia coberto pelo calendário.");
        if (inicio > fim)
        {
            recusas.Add(new("fimDaCobertura", new DomainError(CalendarioDiasUteisErrorCodes.CoberturaInvertida, "O último dia coberto deve ser igual ou posterior ao primeiro dia coberto.")));
        }
        if (inicio is { } primeiro && fim is { } ultimo && recusas.Count == 0)
        {
            return Result<CoberturaDoCalendario>.Success(new CoberturaDoCalendario(primeiro, ultimo));
        }
        return Result<CoberturaDoCalendario>.ValidationFailure(recusas);
    }

    private static void AdicionarRecusaSeAusente(List<FieldError> recusas, DateOnly? data, string campo, string mensagem)
    {
        if (data is null)
        {
            recusas.Add(new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem)));
        }
    }

    public bool Contem(DateOnly data) => data >= Inicio && data <= Fim;

    public static FieldError RecusarAusencia() => new(null, CoberturaNaoDeclarada);

    public FieldError? ConferirDia(string campo, DateOnly data) => data != default && !Contem(data)
        ? new FieldError($"{campo}.data", new DomainError(
            CalendarioDiasUteisErrorCodes.DiaForaDaCobertura,
            "A data do dia não útil está fora do período coberto pelo calendário."))
        : null;
}

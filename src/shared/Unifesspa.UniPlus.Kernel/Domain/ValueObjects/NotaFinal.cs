namespace Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Results;

public sealed record NotaFinal
{
    /// <summary>Dígitos totais da coluna (<c>numeric(9,4)</c>): comporta notas até 99.999,9999.</summary>
    public const int Precisao = 9;

    /// <summary>Número máximo de casas decimais aceitas na nota.</summary>
    public const int Escala = 4;

    public decimal Valor { get; }

    private NotaFinal(decimal valor) => Valor = valor;

    public static Result<NotaFinal> Criar(decimal valor)
    {
        if (valor < 0)
            return Result<NotaFinal>.Failure(new DomainError("NotaFinal.Negativa", "Nota final não pode ser negativa."));

        if (TemCasasAlemDaEscala(valor))
            return Result<NotaFinal>.Failure(new DomainError("NotaFinal.CasasAlemDaEscala", $"A nota final aceita no máximo {Escala} casas decimais."));

        return Result<NotaFinal>.Success(new NotaFinal(valor));
    }

    public static bool TemCasasAlemDaEscala(decimal valor) => Math.Round(valor, Escala) != valor;

    public override string ToString() => Valor.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
}

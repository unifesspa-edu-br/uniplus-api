namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// A contagem de consultas de conta de quem consulta, no período em curso. Guarda só o resumo da conta de quem consulta, a
/// quantidade, a quantidade permitida e o período: nunca o CPF, o índice dele nem a conta procurada.
/// </summary>
public sealed class LimiteDeConsultaDeContaRecord
{
    /// <summary>O resumo SHA-256, em hexadecimal minúsculo, do emissor e do identificador da conta de quem consulta.</summary>
    public string ResumoDaConta { get; set; } = string.Empty;

    /// <summary>Quantas consultas foram reservadas no período em curso; passa do limite em um quando há excesso.</summary>
    public int Quantidade { get; set; }

    /// <summary>Quantas consultas o período em curso permite: a quantidade configurada quando ele começou.</summary>
    public int QuantidadePermitida { get; set; }

    public DateTimeOffset InicioDoPeriodo { get; set; }

    public DateTimeOffset VenceEm { get; set; }
}

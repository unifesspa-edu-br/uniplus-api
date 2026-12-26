namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

/// <summary>O pedido de código antes do intervalo ou acima do limite em 24 horas.</summary>
public sealed class AguardeParaNovoCodigoException : Exception
{
    public AguardeParaNovoCodigoException(TimeSpan tempoRestante)
        : this("Aguarde para pedir um novo código.") => TempoRestante = tempoRestante;

    public AguardeParaNovoCodigoException()
    {
    }

    public AguardeParaNovoCodigoException(string message)
        : base(message)
    {
    }

    public AguardeParaNovoCodigoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public TimeSpan TempoRestante { get; }
}

namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using Microsoft.Extensions.Options;

public sealed class EmailEntregaOptions
{
    public const string SectionName = "Email:Entrega";
    public TimeSpan IntervaloDaLimpeza { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan PrazoMaximoPendente { get; set; } = TimeSpan.FromHours(2);
    public TimeSpan RetencaoDoConteudoFalho { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan RetencaoDoConteudoComAceiteIncerto { get; set; } = TimeSpan.FromDays(3);
    public TimeSpan GuardaDoRegistroAposAceite { get; set; } = TimeSpan.FromDays(30);
}

internal sealed class EmailEntregaOptionsValidator : IValidateOptions<EmailEntregaOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailEntregaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> falhas = [];
        Validar(nameof(options.IntervaloDaLimpeza), options.IntervaloDaLimpeza, falhas);
        Validar(nameof(options.PrazoMaximoPendente), options.PrazoMaximoPendente, falhas);
        Validar(nameof(options.RetencaoDoConteudoFalho), options.RetencaoDoConteudoFalho, falhas);
        Validar(nameof(options.RetencaoDoConteudoComAceiteIncerto), options.RetencaoDoConteudoComAceiteIncerto, falhas);
        Validar(nameof(options.GuardaDoRegistroAposAceite), options.GuardaDoRegistroAposAceite, falhas);
        return falhas.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }

    private static void Validar(string nome, TimeSpan valor, List<string> falhas)
    {
        if (valor <= TimeSpan.Zero)
        {
            falhas.Add($"{EmailEntregaOptions.SectionName}:{nome} deve ser maior que zero.");
        }
    }
}

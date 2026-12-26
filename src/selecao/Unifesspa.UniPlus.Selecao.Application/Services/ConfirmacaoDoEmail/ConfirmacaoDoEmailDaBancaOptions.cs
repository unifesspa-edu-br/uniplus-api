namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using Domain.Enums;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A configuração da confirmação do endereço da entrevista por videoconferência.</summary>
public sealed class ConfirmacaoDoEmailDaBancaOptions
{
    public const string SectionName = "Selecao:ConfirmacaoDoEmailDaBanca";

    /// <summary><c>INDISPONIVEL</c>, <c>OPCIONAL</c> ou <c>OBRIGATORIO</c>. Sem configuração, o código não é enviado nem exigido.</summary>
    public string PedidoDeConfirmacao { get; set; } = PedidoDeConfirmacaoDoEmail.Indisponivel.Codigo();

    public TimeSpan Validade { get; set; } = TimeSpan.FromMinutes(15);

    public int Tentativas { get; set; } = 5;

    public TimeSpan Intervalo { get; set; } = TimeSpan.FromMinutes(2);

    public int LimiteEm24Horas { get; set; } = 10;

    /// <summary>O valor desconhecido não passa na partida; por isso a leitura cai em indisponível.</summary>
    public PedidoDeConfirmacaoDoEmail Pedido() => Conhecido() ?? PedidoDeConfirmacaoDoEmail.Indisponivel;

    public PedidoDeConfirmacaoDoEmail? Conhecido() =>
        Enum.GetValues<PedidoDeConfirmacaoDoEmail>()
            .Cast<PedidoDeConfirmacaoDoEmail?>()
            .FirstOrDefault(valor => string.Equals(valor!.Value.Codigo(), PedidoDeConfirmacao, StringComparison.Ordinal));
}

public sealed class ConfirmacaoDoEmailDaBancaOptionsValidator : IValidateOptions<ConfirmacaoDoEmailDaBancaOptions>
{
    public ValidateOptionsResult Validate(string? name, ConfirmacaoDoEmailDaBancaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        string[] falhas = [.. Falhas(options)];

        return falhas.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }

    private static IEnumerable<string> Falhas(ConfirmacaoDoEmailDaBancaOptions options)
    {
        const string Secao = ConfirmacaoDoEmailDaBancaOptions.SectionName;

        if (options.Conhecido() is null)
            yield return $"{Secao}:{nameof(options.PedidoDeConfirmacao)} aceita INDISPONIVEL, OPCIONAL ou OBRIGATORIO.";

        if (options.Validade <= TimeSpan.Zero || options.Intervalo < TimeSpan.Zero)
            yield return $"{Secao}: a validade é maior que zero e o intervalo não é negativo.";

        if (options.Tentativas < 1 || options.LimiteEm24Horas < 1)
            yield return $"{Secao}: as tentativas e o limite em 24 horas são de pelo menos 1.";
    }
}

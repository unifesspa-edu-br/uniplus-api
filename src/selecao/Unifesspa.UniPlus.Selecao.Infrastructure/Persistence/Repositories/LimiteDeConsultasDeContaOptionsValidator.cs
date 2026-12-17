namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.Extensions.Options;

/// <summary>
/// Confere, na subida, a quantidade e a duração do limite de consultas de conta e informa as duas falhas de uma vez. Valor
/// ausente conta como zero e falha: a API não sobe sem o limite configurado.
/// </summary>
internal sealed class LimiteDeConsultasDeContaOptionsValidator : IValidateOptions<LimiteDeConsultasDeContaOptions>
{
    public ValidateOptionsResult Validate(string? name, LimiteDeConsultasDeContaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> falhas = FalhasDe(options);

        return falhas.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }

    private static List<string> FalhasDe(LimiteDeConsultasDeContaOptions options)
    {
        List<string> falhas = [];
        if (options.Quantidade < 1 || options.Quantidade > LimiteDeConsultasDeContaOptions.QuantidadeMaxima)
        {
            falhas.Add($"{LimiteDeConsultasDeContaOptions.SectionName}:Quantidade deve ficar entre 1 e {LimiteDeConsultasDeContaOptions.QuantidadeMaxima}.");
        }

        if (options.Duracao <= TimeSpan.Zero || options.Duracao > LimiteDeConsultasDeContaOptions.DuracaoMaxima)
        {
            falhas.Add($"{LimiteDeConsultasDeContaOptions.SectionName}:Duracao deve ser maior que zero e de no máximo {LimiteDeConsultasDeContaOptions.DuracaoMaxima}.");
        }

        return falhas;
    }
}

namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.Extensions.Options;

/// <summary>
/// Confere, na subida, todas as opções da consulta quando ela está habilitada e informa todas as falhas de uma vez.
/// Desligada (sem endereço base), nada é conferido.
/// </summary>
internal sealed class ContasPorCpfOptionsValidator : IValidateOptions<ContasPorCpfOptions>
{
    public ValidateOptionsResult Validate(string? name, ContasPorCpfOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.EstaHabilitada)
        {
            return ValidateOptionsResult.Success;
        }

        List<string> falhas = [];
        ConferirEnderecos(options, falhas);
        ConferirCredencial(options, falhas);
        ConferirTempos(options, falhas);

        return falhas.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(falhas);
    }

    private static void ConferirEnderecos(ContasPorCpfOptions options, List<string> falhas)
    {
        if (!EnderecoSeguroAbsoluto(options.BaseUrl))
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:BaseUrl precisa ser uma URL absoluta https; http só é aceito para localhost, 127.0.0.1 ou ::1.");
        }

        if (!EnderecoSeguroAbsoluto(options.TokenEndpoint))
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:TokenEndpoint precisa ser uma URL absoluta https; http só é aceito para localhost, 127.0.0.1 ou ::1.");
        }

        if (!CaminhoValido(options.CaminhoDaConsulta))
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:CaminhoDaConsulta precisa começar por barra e não ter parâmetros.");
        }
    }

    private static void ConferirCredencial(ContasPorCpfOptions options, List<string> falhas)
    {
        if (string.IsNullOrWhiteSpace(options.ClientId))
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:ClientId é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:ClientSecret é obrigatório.");
        }
    }

    private static void ConferirTempos(ContasPorCpfOptions options, List<string> falhas)
    {
        if (options.TempoMaximoDeEsperaEmSegundos <= 0)
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:TempoMaximoDeEsperaEmSegundos precisa ser maior que zero.");
        }

        if (options.MargemDeRenovacaoDoTokenEmSegundos <= 0)
        {
            falhas.Add($"{ContasPorCpfOptions.SectionName}:MargemDeRenovacaoDoTokenEmSegundos precisa ser maior que zero.");
        }
    }

    // O CPF, o token e a credencial do cliente de serviço viajam nestas duas chamadas: sem TLS só em máquina local.
    private static bool EnderecoSeguroAbsoluto(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && EhMaquinaLocal(uri)));

    private static bool EhMaquinaLocal(Uri uri) =>
        string.Equals(uri.DnsSafeHost, "localhost", StringComparison.OrdinalIgnoreCase)
        || uri.DnsSafeHost is "127.0.0.1" or "::1";

    private static bool CaminhoValido(string? caminho) =>
        !string.IsNullOrWhiteSpace(caminho)
        && caminho.StartsWith('/')
        && !caminho.StartsWith("//", StringComparison.Ordinal)
        && !caminho.Contains('?', StringComparison.Ordinal)
        && !caminho.Contains('#', StringComparison.Ordinal);
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

/// <summary>
/// Configuração da consulta à API acadêmica. Sem <see cref="BaseUrl"/>, a consulta fica desligada. O segredo do cliente de
/// serviço vem do cofre de segredos.
/// </summary>
public sealed class ApiAcademicaOptions
{
    public const string SectionName = "ApiAcademica";

    /// <summary>Endereço da API acadêmica, sem o caminho da operação (por exemplo, <c>https://academico.exemplo</c>).</summary>
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>Tempo máximo da consulta inteira, com o token, a repetição e a leitura da resposta.</summary>
    public int TimeoutTotalEmSegundos { get; init; } = 12;

    /// <summary>Tempo máximo de cada tentativa, com o token.</summary>
    public int TimeoutPorTentativaEmSegundos { get; init; } = 5;

    public ApiAcademicaOAuthOptions OAuth { get; init; } = new();

    public bool EstaHabilitada => !string.IsNullOrWhiteSpace(BaseUrl);
}

/// <summary>A credencial com que o cliente de serviço do Uni+ obtém o token para a API acadêmica.</summary>
public sealed class ApiAcademicaOAuthOptions
{
    public string TokenEndpoint { get; init; } = string.Empty;

    public string ClientId { get; init; } = string.Empty;

    public string ClientSecret { get; init; } = string.Empty;

    /// <summary>O escopo que a API acadêmica exige no token.</summary>
    public string Scope { get; init; } = string.Empty;

    /// <summary>Quanto antes do vencimento o token guardado deixa de ser reaproveitado.</summary>
    public int MargemDeRenovacaoEmSegundos { get; init; } = 30;
}

namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// Configuração da consulta de conta pelo CPF no Keycloak. Nenhum valor tem padrão no código: tudo vem da configuração
/// do ambiente, e o segredo do cliente de serviço vem do cofre de segredos. Sem <see cref="BaseUrl"/>, a consulta fica
/// desligada.
/// </summary>
internal sealed class ContasPorCpfOptions
{
    public const string SectionName = "ContasPorCpf";

    /// <summary>Endereço do Keycloak, sem caminho (por exemplo, <c>https://identidade.exemplo</c>).</summary>
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>Caminho completo da operação de consulta, começando por barra, sem parâmetros.</summary>
    public string CaminhoDaConsulta { get; init; } = string.Empty;

    /// <summary>Endereço completo em que o cliente de serviço obtém o token de acesso.</summary>
    public string TokenEndpoint { get; init; } = string.Empty;

    public string ClientId { get; init; } = string.Empty;

    public string ClientSecret { get; init; } = string.Empty;

    /// <summary>Tempo máximo de espera de cada chamada ao Keycloak, para o token e para a consulta.</summary>
    public int TempoMaximoDeEsperaEmSegundos { get; init; }

    /// <summary>Quanto antes do vencimento o token guardado deixa de ser reaproveitado.</summary>
    public int MargemDeRenovacaoDoTokenEmSegundos { get; init; }

    public bool EstaHabilitada => !string.IsNullOrWhiteSpace(BaseUrl);
}

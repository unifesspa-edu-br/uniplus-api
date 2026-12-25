namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

/// <summary>Configuração do cliente Google Workspace fornecida pelo chart da API.</summary>
internal sealed class GoogleWorkspaceOptions
{
    public const string SectionName = "GoogleWorkspace";

    public const string ChaveDeHabilitacao = "Enabled";

    public string OrganizerEmail { get; init; } = string.Empty;

    public string ServiceAccountEmail { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    public string TokenFile { get; init; } = string.Empty;

    public string ProxyUrl { get; init; } = string.Empty;
}

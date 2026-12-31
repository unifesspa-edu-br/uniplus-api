namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Text.RegularExpressions;

using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Configuração lida na subida. Erros desabilitam o acesso e são registrados pelo nome da opção.</summary>
internal sealed partial class ConfiguracaoDoAcessoAoGoogle : IIntegracaoDasSalas
{
    public ConfiguracaoDoAcessoAoGoogle(IConfiguration configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IConfigurationSection secao = configuracao.GetSection(GoogleWorkspaceOptions.SectionName);
        Opcoes = LerOpcoes(secao);
        (Situacao, OpcoesNaoInformadas) = secao.Value is null
            ? Avaliar(secao.GetSection(GoogleWorkspaceOptions.ChaveDeHabilitacao))
            : Incompleta([GoogleWorkspaceOptions.SectionName]);
    }

    public GoogleWorkspaceOptions Opcoes { get; }

    public SituacaoDaIntegracaoComOGoogle Situacao { get; }

    public bool Ligada => Situacao == SituacaoDaIntegracaoComOGoogle.Ligada;

    public IReadOnlyList<string> OpcoesNaoInformadas { get; }

    public string AudienceDoSts => Opcoes.Audience["https:".Length..];

    public Uri? EnderecoDoProxy => Uri.TryCreate(Opcoes.ProxyUrl, UriKind.Absolute, out Uri? proxy)
        && string.Equals(proxy.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
        && proxy.UserInfo.Length == 0 && string.Equals(proxy.PathAndQuery, "/", StringComparison.Ordinal)
        && proxy.Fragment.Length == 0
        ? proxy
        : null;

    private static GoogleWorkspaceOptions LerOpcoes(IConfigurationSection secao) => new()
    {
        OrganizerEmail = secao[nameof(GoogleWorkspaceOptions.OrganizerEmail)] ?? string.Empty,
        ServiceAccountEmail = secao[nameof(GoogleWorkspaceOptions.ServiceAccountEmail)] ?? string.Empty,
        Audience = secao[nameof(GoogleWorkspaceOptions.Audience)] ?? string.Empty,
        TokenFile = secao[nameof(GoogleWorkspaceOptions.TokenFile)] ?? string.Empty,
        ProxyUrl = secao[nameof(GoogleWorkspaceOptions.ProxyUrl)] ?? string.Empty,
    };

    private (SituacaoDaIntegracaoComOGoogle, IReadOnlyList<string>) Avaliar(IConfigurationSection habilitacao)
    {
        if (habilitacao.GetChildren().Any())
        {
            return Incompleta([Nome(GoogleWorkspaceOptions.ChaveDeHabilitacao)]);
        }

        if (string.IsNullOrWhiteSpace(habilitacao.Value))
        {
            return (SituacaoDaIntegracaoComOGoogle.Desligada, []);
        }

        return bool.TryParse(habilitacao.Value, out bool habilitada)
            ? Conferir(habilitada)
            : Incompleta([Nome(GoogleWorkspaceOptions.ChaveDeHabilitacao)]);
    }

    private (SituacaoDaIntegracaoComOGoogle, IReadOnlyList<string>) Conferir(bool habilitada)
    {
        if (!habilitada)
        {
            return (SituacaoDaIntegracaoComOGoogle.Desligada, []);
        }

        string[] naoInformadas = [.. OpcoesInvalidas()];
        return naoInformadas.Length == 0
            ? (SituacaoDaIntegracaoComOGoogle.Ligada, [])
            : Incompleta(naoInformadas);
    }

    private IEnumerable<string> OpcoesInvalidas() =>
        new (string Opcao, bool Valida)[]
        {
            (nameof(Opcoes.OrganizerEmail), !string.IsNullOrWhiteSpace(Opcoes.OrganizerEmail)),
            (nameof(Opcoes.ServiceAccountEmail), !string.IsNullOrWhiteSpace(Opcoes.ServiceAccountEmail)),
            (nameof(Opcoes.Audience), AudienceDoProvedorWif().IsMatch(Opcoes.Audience)),
            (nameof(Opcoes.TokenFile), Path.IsPathFullyQualified(Opcoes.TokenFile) && !Opcoes.TokenFile.Contains('\0', StringComparison.Ordinal)),
            (nameof(Opcoes.ProxyUrl), EnderecoDoProxy is not null),
        }
        .Where(static opcao => !opcao.Valida)
        .Select(static opcao => Nome(opcao.Opcao));

    private static (SituacaoDaIntegracaoComOGoogle, IReadOnlyList<string>) Incompleta(IReadOnlyList<string> naoInformadas) =>
        (SituacaoDaIntegracaoComOGoogle.LigadaComConfiguracaoIncompleta, naoInformadas);

    [GeneratedRegex(
        @"\Ahttps://iam\.googleapis\.com/projects/[0-9]+/locations/global/workloadIdentityPools/[a-z0-9-]+/providers/[a-z0-9-]+\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex AudienceDoProvedorWif();

    private static string Nome(string opcao) => $"{GoogleWorkspaceOptions.SectionName}:{opcao}";
}

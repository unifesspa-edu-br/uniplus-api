namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;

/// <summary>
/// Confere todas as opções da consulta à API acadêmica e informa todas as falhas de uma vez, pelo nome da opção e sem o
/// valor. Sem endereço, nada é conferido.
/// </summary>
internal static class ApiAcademicaOptionsValidator
{
    // A biblioteca que aplica os limites de tempo não aceita mais que um dia.
    private const int MaximoEmSegundos = 86_400;

    private const string RegraDoEndereco = "precisa ser uma URL absoluta https; http só é aceito para localhost, 127.0.0.1 ou ::1.";

    public static IReadOnlyList<string> Conferir(ApiAcademicaOptions opcoes) =>
        opcoes.EstaHabilitada
            ? [.. ConferirEnderecos(opcoes), .. ConferirCredencial(opcoes.OAuth), .. ConferirTempos(opcoes)]
            : [];

    /// <summary>A falha de uma opção, identificada pelo caminho dela dentro da seção.</summary>
    public static string Falha(string opcao, string regra) => $"{ApiAcademicaOptions.SectionName}:{opcao} {regra}";

    private static IEnumerable<string> ConferirEnderecos(ApiAcademicaOptions opcoes)
    {
        if (!EnderecoDeServico.EhSeguro(opcoes.BaseUrl))
        {
            yield return Falha("BaseUrl", RegraDoEndereco);
        }

        if (!EnderecoDeServico.EhSeguro(opcoes.OAuth.TokenEndpoint))
        {
            yield return Falha("OAuth:TokenEndpoint", RegraDoEndereco);
        }
    }

    private static IEnumerable<string> ConferirCredencial(ApiAcademicaOAuthOptions oauth) =>
        new (string Opcao, string Valor)[]
        {
            ("OAuth:ClientId", oauth.ClientId),
            ("OAuth:ClientSecret", oauth.ClientSecret),
            ("OAuth:Scope", oauth.Scope),
        }
        .Where(static par => string.IsNullOrWhiteSpace(par.Valor))
        .Select(static par => Falha(par.Opcao, "é obrigatório."));

    private static IEnumerable<string> ConferirTempos(ApiAcademicaOptions opcoes)
    {
        if (opcoes.TimeoutTotalEmSegundos is <= 0 or > MaximoEmSegundos)
        {
            yield return Falha("TimeoutTotalEmSegundos", $"precisa estar entre 1 e {MaximoEmSegundos}.");
        }

        if (opcoes.TimeoutPorTentativaEmSegundos <= 0 || opcoes.TimeoutPorTentativaEmSegundos > opcoes.TimeoutTotalEmSegundos)
        {
            yield return Falha("TimeoutPorTentativaEmSegundos", "precisa ser maior que zero e não passar do tempo total.");
        }

        if (opcoes.OAuth.MargemDeRenovacaoEmSegundos <= 0)
        {
            yield return Falha("OAuth:MargemDeRenovacaoEmSegundos", "precisa ser maior que zero.");
        }
    }
}

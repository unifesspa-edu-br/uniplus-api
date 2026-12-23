namespace Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>
/// Como o Uni+ se identifica no Keycloak para consultar outro serviço (<c>client_credentials</c>).
/// </summary>
internal sealed record CredencialDeServico
{
    /// <summary>
    /// Nome do serviço nas mensagens de falha e de registro, que o usam depois de "ao", "do" e "no": precisa ser masculino.
    /// </summary>
    public required string Servico { get; init; }

    /// <summary>Seção da configuração de onde vieram os dados, citada quando algum deles falta (ex.: <c>Geo:OAuth</c>).</summary>
    public required string Secao { get; init; }

    /// <summary>Endereço do token como está na configuração: só é conferido quando alguém pede o token.</summary>
    public required string EnderecoDoToken { get; init; }

    public required string ClientId { get; init; }

    public required string Segredo { get; init; }

    public string? Escopo { get; init; }

    /// <summary>Quanto tempo antes do vencimento o token deixa de ser reaproveitado.</summary>
    public required TimeSpan MargemDeRenovacao { get; init; }

    // O texto gerado para o record incluiria o segredo.
    public override string ToString() => $"{nameof(CredencialDeServico)} {{ Servico = {Servico}, ClientId = {ClientId} }}";
}

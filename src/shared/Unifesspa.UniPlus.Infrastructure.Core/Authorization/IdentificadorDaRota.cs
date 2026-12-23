namespace Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using Microsoft.AspNetCore.Routing;

/// <summary>A leitura, pelos filtros de autorização, do identificador que a rota traz.</summary>
public static class IdentificadorDaRota
{
    /// <summary>
    /// Lê o identificador do parâmetro da rota. O parâmetro ausente ou que não seja Guid devolve
    /// <see cref="Guid.Empty"/>, que nunca identifica um registro: quem decide o acesso cai na recusa, sem exceção.
    /// </summary>
    /// <param name="rota">Os dados da rota da requisição.</param>
    /// <param name="parametro">Nome do parâmetro na rota.</param>
    public static Guid Ler(RouteData rota, string parametro)
    {
        ArgumentNullException.ThrowIfNull(rota);

        return rota.Values.TryGetValue(parametro, out object? valor) && Guid.TryParse(valor?.ToString(), out Guid id)
            ? id
            : Guid.Empty;
    }
}

namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

/// <summary>
/// Os papéis de governança que uma mesma pessoa não exerce ao mesmo tempo: gestor de acessos, Representante do controlador
/// e gestor de proteção de dados são incompatíveis dois a dois, em qualquer ordem (ADR-0162).
/// </summary>
public static class PapeisIncompativeis
{
    /// <summary>Os perfis que a pessoa não pode ter vigentes para receber perfilId; vazia no perfil comum.</summary>
    public static IReadOnlyList<Guid> PerfisIncompativeisCom(Guid perfilId) =>
        PerfisDeSistema.EhDeGovernanca(perfilId) ? [.. PerfisDeSistema.DeGovernanca.Where(id => id != perfilId)] : [];
}

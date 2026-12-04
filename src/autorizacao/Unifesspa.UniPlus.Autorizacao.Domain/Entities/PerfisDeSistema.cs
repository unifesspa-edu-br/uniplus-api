namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;

/// <summary>Identidade e texto de um perfil de governança, como a carga inicial os grava.</summary>
public sealed record DadosDoPerfilDeSistema(Guid Id, string Nome, string Descricao);

/// <summary>Identificadores fixos dos perfis de sistema, gravados pela carga inicial.</summary>
public static class PerfisDeSistema
{
    public static readonly Guid GestorDeAcessosId = new("019a0000-0000-7000-8000-000000000001");

    public static readonly Guid RepresentanteDoControladorId = new("019a0000-0000-7000-8000-000000000002");

    public static readonly Guid GestorDeProtecaoDeDadosId = new("019a0000-0000-7000-8000-000000000003");

    public static IReadOnlyList<Guid> DeGovernanca { get; } =
        Array.AsReadOnly<Guid>([GestorDeAcessosId, RepresentanteDoControladorId, GestorDeProtecaoDeDadosId]);

    /// <summary>O perfil é um dos perfis de governança, que só a carga inicial cria.</summary>
    public static bool EhDeGovernanca(Guid perfilId) =>
        DeGovernanca.Contains(perfilId);

    private static readonly DadosDoPerfilDeSistema DadosDoGestorDeAcessos = new(
        GestorDeAcessosId,
        "Gestor de acessos",
        "Opera as concessões de acesso, mantém os perfis de acesso e publica o Termo de Confidencialidade e Responsabilidade.");

    private static readonly DadosDoPerfilDeSistema DadosDoRepresentanteDoControlador = new(
        RepresentanteDoControladorId,
        "Representante do controlador",
        "Decide, em nome da Unifesspa, a segunda etapa dos pedidos com dado pessoal, as versões protegidas de perfil, a revisão das concessões e a proteção do catálogo, e conduz a revisão periódica dos acessos.");

    private static readonly DadosDoPerfilDeSistema DadosDoGestorDeProtecaoDeDados = new(
        GestorDeProtecaoDeDadosId,
        "Gestor de proteção de dados",
        "Acompanha o tratamento de dados pessoais na gestão de acessos: consulta pedidos, concessões, revisões, versões de perfil, revisão das concessões e catálogo, registra manifestação técnica na proteção do catálogo e solicita providências sobre concessões, sem aprovar, recusar nem revogar.");

    /// <summary>A identidade e o texto do perfil de governança, a única fonte do que a carga inicial grava.</summary>
    public static DadosDoPerfilDeSistema De(TipoDeGovernanca governanca) =>
        governanca switch
        {
            TipoDeGovernanca.GestorDeAcessos => DadosDoGestorDeAcessos,
            TipoDeGovernanca.RepresentanteDoControlador => DadosDoRepresentanteDoControlador,
            TipoDeGovernanca.GestorDeProtecaoDeDados => DadosDoGestorDeProtecaoDeDados,
            _ => throw new ArgumentOutOfRangeException(nameof(governanca), governanca, "Papel de governança sem perfil de sistema."),
        };
}

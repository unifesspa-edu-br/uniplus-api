namespace Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// O que a consulta de conta pelo CPF concluiu. É um fato à parte da decisão de acesso: quem consulta pode estar
/// autorizado e, mesmo assim, a busca não encontrar conta, não ser feita ou falhar.
/// </summary>
public enum SituacaoDaBuscaDeConta
{
    /// <summary>A busca encontrou uma única conta habilitada para o CPF informado.</summary>
    Encontrada = 0,

    /// <summary>O emissor confirmou que não há conta disponível para o CPF: ausente, desativada ou ambígua.</summary>
    SemContaDisponivel = 1,

    /// <summary>
    /// A busca não chegou ao emissor: o acesso foi recusado, o lugar da banca não se resolveu, o CPF era inválido ou o
    /// limite de consultas estava esgotado.
    /// </summary>
    BuscaNaoExecutada = 2,

    /// <summary>A busca foi enviada ao emissor, que não confirmou nem a existência nem a ausência da conta.</summary>
    FalhaNaBusca = 3,

    /// <summary>A conta existe, mas o e-mail dela não é institucional: ela não recebe perfil.</summary>
    ContaSemEmailInstitucional = 4,
}

namespace Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>
/// Extrai o nome da constraint de banco que uma gravação violou (UNIQUE, CHECK ou EXCLUDE), para que quem grava a traduza
/// em recusa nomeada.
/// </summary>
/// <remarks>
/// O tipo da exceção é inspecionado por <see cref="Type.FullName"/> e <c>SqlState</c> e <c>ConstraintName</c> são lidos
/// por reflexão da exceção interna, cujo formato é estável na API pública do <c>Npgsql.PostgresException</c>: a camada de
/// aplicação não passa a depender dos pacotes do EF Core nem do Npgsql.
/// </remarks>
public static class ConstraintVioladaNaGravacao
{
    private const string ViolacaoDeUnicidade = "23505";
    private const string ViolacaoDeCheck = "23514";
    private const string ViolacaoDeExclusao = "23P01";
    private const string TipoDaExcecaoDeGravacao = "Microsoft.EntityFrameworkCore.DbUpdateException";

    /// <summary>
    /// O nome da constraint violada quando a exceção é uma <c>DbUpdateException</c> sobre uma violação de unicidade
    /// (23505), CHECK (23514) ou exclusão (23P01); <see langword="null"/> caso contrário, e então quem chama deve propagá-la.
    /// </summary>
    public static string? NomeDaConstraintViolada(Exception excecao) => NomeDaConstraintViolada(excecao, false);

    /// <summary>Obtém somente o nome da constraint de uma violação de unicidade.</summary>
    public static string? NomeDaConstraintDeUnicidadeViolada(Exception excecao) => NomeDaConstraintViolada(excecao, true);

    private static string? NomeDaConstraintViolada(Exception excecao, bool somenteUnicidade)
    {
        ArgumentNullException.ThrowIfNull(excecao);

        if (!string.Equals(excecao.GetType().FullName, TipoDaExcecaoDeGravacao, StringComparison.Ordinal)
            || excecao.InnerException is not { } interna)
        {
            return null;
        }

        Type tipoInterno = interna.GetType();
        string? estado = tipoInterno.GetProperty("SqlState")?.GetValue(interna) as string;

        return estado == ViolacaoDeUnicidade || (!somenteUnicidade && estado is ViolacaoDeCheck or ViolacaoDeExclusao)
            ? tipoInterno.GetProperty("ConstraintName")?.GetValue(interna) as string
            : null;
    }
}

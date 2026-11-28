namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Reconhece a violação (23505) do índice único parcial da sigla viva do campus,
/// <c>ux_campus_sigla_ativos</c>. Lê <c>SqlState</c> e <c>ConstraintName</c> por reflexão na exceção
/// interna e compara o tipo externo pelo nome, para a camada Application não depender do
/// Entity Framework nem do provedor do Postgres.
/// </summary>
internal static class UniqueConstraintViolation
{
    private const string UniqueViolationSqlState = "23505";

    private const string DbUpdateExceptionFullName = "Microsoft.EntityFrameworkCore.DbUpdateException";

    /// <summary>
    /// A recusa de sigla já existente quando a exceção é a violação do índice da sigla;
    /// <see langword="null"/> para qualquer outra exceção, que o chamador deve deixar propagar.
    /// </summary>
    public static FieldError? RecusaDoIndiceViolado(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        return string.Equals(ConstraintViolada(ex), RestricoesDoBanco.CampusSiglaAtivos, StringComparison.Ordinal)
            ? GravacaoDoCampus.SiglaJaExiste()
            : null;
    }

    private static string? ConstraintViolada(Exception ex)
    {
        if (!string.Equals(ex.GetType().FullName, DbUpdateExceptionFullName, StringComparison.Ordinal)
            || ex.InnerException is not { } inner)
        {
            return null;
        }

        Type tipo = inner.GetType();
        string? sqlState = tipo.GetProperty("SqlState")?.GetValue(inner) as string;

        return string.Equals(sqlState, UniqueViolationSqlState, StringComparison.Ordinal)
            ? tipo.GetProperty("ConstraintName")?.GetValue(inner) as string
            : null;
    }
}

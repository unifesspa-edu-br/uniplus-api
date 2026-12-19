namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

internal static class DecisaoDoConflitoDoInepConstraintViolation
{
    internal static bool EhConflito(Exception excecao)
    {
        ArgumentNullException.ThrowIfNull(excecao);
        if (!string.Equals(excecao.GetType().FullName, "Microsoft.EntityFrameworkCore.DbUpdateException", StringComparison.Ordinal)
            || excecao.InnerException is not { } interna)
        {
            return false;
        }
        Type tipo = interna.GetType();
        string? estado = tipo.GetProperty("SqlState")?.GetValue(interna) as string;
        string? indice = tipo.GetProperty("ConstraintName")?.GetValue(interna) as string;
        return string.Equals(estado, "23505", StringComparison.Ordinal) && indice is "ux_decisoes_do_conflito_do_inep_primeira" or "ux_decisoes_do_conflito_do_inep_substitui";
    }
}

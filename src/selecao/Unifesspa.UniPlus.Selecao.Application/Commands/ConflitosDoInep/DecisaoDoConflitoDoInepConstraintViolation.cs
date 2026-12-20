namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

internal static class DecisaoDoConflitoDoInepConstraintViolation
{
    internal static bool EhConflito(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao)
            is "ux_decisoes_do_conflito_do_inep_primeira" or "ux_decisoes_do_conflito_do_inep_substitui";
}

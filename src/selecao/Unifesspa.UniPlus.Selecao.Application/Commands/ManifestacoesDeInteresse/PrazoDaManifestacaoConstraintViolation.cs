namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Reconhece a gravação que perdeu para outra do prazo da mesma chamada: o primeiro prazo ou a mesma substituição.</summary>
internal static class PrazoDaManifestacaoConstraintViolation
{
    internal static bool EhConflito(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao)
            is "ux_prazos_manifestacao_interesse_primeiro" or "ux_prazos_manifestacao_interesse_substitui";
}

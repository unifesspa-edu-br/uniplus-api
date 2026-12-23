namespace Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Reconhece a gravação que perdeu para outra o primeiro parecer da inscrição ou a substituição do parecer vigente.</summary>
internal static class ParecerDaClassificacaoConstraintViolation
{
    internal static bool EhConflito(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao)
            is "ux_pareceres_da_classificacao_primeiro" or "ux_pareceres_da_classificacao_substitui";
}

namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Reconhece a gravação que perdeu para outra confirmação da mesma inscrição na mesma chamada.</summary>
internal static class ManifestacaoDeInteresseConstraintViolation
{
    internal static bool JaConfirmada(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) == "ux_manifestacoes_de_interesse_inscricao_chamada";
}

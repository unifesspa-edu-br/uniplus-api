namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

internal static class CapacidadeDeDecidirHomologacao
{
    internal static async Task<Result<bool>> ConsultarAsync(
        ResolvedorDoAtoDaBancaDaHomologacao resolvedor, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> contextos = await resolvedor.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (contextos.IsFailure) return Result<bool>.Failure(contextos.Error!);
        foreach (AtoAutorizadoDaBanca ato in contextos.Value!)
        {
            Result<ResourceContext> recurso = ato.Recurso(processoId, PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito.Sensibilidade);
            if (recurso.IsFailure) continue;
            ResultadoDoAcesso resultado = await verificador.PodeAsync(
                PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito, recurso.Value!, cancellationToken).ConfigureAwait(false);
            if (resultado is ResultadoDoAcesso.IdentidadeIncompleta) return Result<bool>.Failure(AcessoAoProcesso.Recusa(resultado));
            if (resultado is ResultadoDoAcesso.Permitido) return Result<bool>.Success(true);
        }

        return Result<bool>.Success(false);
    }
}

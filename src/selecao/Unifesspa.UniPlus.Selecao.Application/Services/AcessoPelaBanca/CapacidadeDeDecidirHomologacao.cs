namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

internal static class CapacidadeDeDecidirHomologacao
{
    internal static async Task<Result<IReadOnlyList<BancaDeHomologacaoDto>>> ConsultarAsync(
        ResolvedorDoAtoDaBancaDaHomologacao resolvedor, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ContextoDaHomologacao>> contextos = await resolvedor.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (contextos.IsFailure) return Result<IReadOnlyList<BancaDeHomologacaoDto>>.Failure(contextos.Error!);
        List<BancaDeHomologacaoDto> permitidas = [];
        foreach (ContextoDaHomologacao contexto in contextos.Value!)
        {
            ResultadoDoAcesso resultado = await CapacidadesNosAtosDoInep.PodeNoContextoAsync(
                verificador, processoId, contexto.Ato, PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, cancellationToken).ConfigureAwait(false);
            if (resultado is ResultadoDoAcesso.IdentidadeIncompleta) return Result<IReadOnlyList<BancaDeHomologacaoDto>>.Failure(AcessoAoProcesso.Recusa(resultado));
            if (resultado is ResultadoDoAcesso.Permitido)
                permitidas.Add(new(contexto.Ato.Fase.FaseId, contexto.Ato.Vinculos.BancaId, contexto.Citacao));
        }

        return Result<IReadOnlyList<BancaDeHomologacaoDto>>.Success(permitidas);
    }
}

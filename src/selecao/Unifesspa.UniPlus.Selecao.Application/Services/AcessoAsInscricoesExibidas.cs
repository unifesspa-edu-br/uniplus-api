namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// O acesso das consultas que exibem inscrições: a resposta só sai depois da decisão permitida e do registro de cada
/// inscrição exibida (ADR-0153).
/// </summary>
public sealed class AcessoAsInscricoesExibidas(IVerificadorDeAcesso verificador)
{
    /// <summary>
    /// A decisão que a consulta exerce: a da classe de dado mais alta permitida ou, sem nenhuma, a da permissão da
    /// consulta. A negativa fica registrada e devolve a recusa que o filtro da rota usa.
    /// </summary>
    public async Task<Result<DecisaoPermitida>> DecidirAsync(DecisaoPermitida? daClasse, PermissionRequirement permissaoDaConsulta,
        ResourceContext inscricoes, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = daClasse
            ?? await verificador.AvaliarAsync(permissaoDaConsulta, inscricoes, cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida permitida)
        {
            return Result<DecisaoPermitida>.Success(permitida);
        }

        await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return Result<DecisaoPermitida>.Failure(
            AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado()));
    }

    /// <summary>Um registro por inscrição exibida; a falha na gravação interrompe a consulta.</summary>
    public Task RegistrarAsync(DecisaoPermitida exercida, IEnumerable<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        Guid[] exibidas = [.. inscricaoIds.Distinct()];
        return exibidas.Length == 0 ? Task.CompletedTask
            : verificador.RegistrarParaCadaAsync(exercida, ResourceTiposSelecao.Inscricao, exibidas, resourceEhInscricao: true, cancellationToken);
    }
}

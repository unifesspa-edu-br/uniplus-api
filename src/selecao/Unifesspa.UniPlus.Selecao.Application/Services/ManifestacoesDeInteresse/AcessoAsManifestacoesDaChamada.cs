namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Decide que campos da lista a pessoa vê, pela permissão de cada classe de dado na unidade da fase, e registra o acesso a
/// cada inscrição exibida.
/// </summary>
public sealed class AcessoAsManifestacoesDaChamada(
    ProjetorDeItens projetor, AcessoAsInscricoesExibidas exibidas, IPortaDePermissaoPorPar porta)
{
    // Da classe mais alta para a mais baixa: o registro leva a mais alta que a pessoa exerceu.
    private static (NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)[] Classes<T>() =>
        [.. ProtecaoDeclaradaNoDto.Pares<T>()
            .Select(static par => (par.Natureza, par.Classificacao)).Distinct().OrderByDescending(static par => par.Classificacao)];

    internal Task<DecisoesDaProjecao> DecidirAsync<T>(ResourceContext inscricoesDoProcesso, CancellationToken cancellationToken) =>
        projetor.DecidirAsync(porta, inscricoesDoProcesso, Classes<T>(), cancellationToken);

    /// <summary>
    /// Registra um acesso por inscrição da página. Sem permissão de classe alguma, a linha traz só o identificador da
    /// confirmação, e o registro leva a permissão de consultar as manifestações. Se ela deixou de valer, a negativa é
    /// registrada e a página não sai.
    /// </summary>
    internal async Task<Result> RegistrarAsync<T>(DecisoesDaProjecao decisoes, ResourceContext inscricoesDoProcesso,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, CancellationToken cancellationToken)
    {
        if (pagina.Count == 0)
        {
            return Result.Success();
        }

        Result<DecisaoPermitida> exercida = await ExercidaAsync<T>(decisoes, inscricoesDoProcesso, cancellationToken).ConfigureAwait(false);
        if (exercida.IsFailure)
        {
            return Result.Failure(exercida.Error!);
        }

        await exibidas.RegistrarAsync(exercida.Value!, pagina.Select(static m => m.InscricaoId), cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private Task<Result<DecisaoPermitida>> ExercidaAsync<T>(
        DecisoesDaProjecao decisoes, ResourceContext inscricoesDoProcesso, CancellationToken cancellationToken) =>
        exibidas.DecidirAsync(
            Classes<T>().Select(par => decisoes.DecisaoDo(par.Natureza, par.Classificacao)).FirstOrDefault(static d => d is not null),
            PermissaoSelecao.ManifestacoesDeInteresseConsultar.Requisito, inscricoesDoProcesso, cancellationToken);
}

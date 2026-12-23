namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Acha a identidade que um item do edital mantém entre versões e o ciclo em que ele está.</summary>
public sealed class LeituraDaOcorrenciaDoItem(LeituraDosCiclosDosItens ciclos)
{
    /// <param name="produtoId">O item, na versão dada.</param>
    internal async Task<Result<OcorrenciaDoItemDoEdital>> LerAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<OcorrenciaDoItemDoEdital>.Failure(lidos.Error!);
        string item = Chave(produtoId, vigente);
        return Result<OcorrenciaDoItemDoEdital>.Success(OcorrenciaDoItemDoEdital.Criar(
            processoSeletivoId, item, lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(item)).Numero));
    }

    /// <summary>Se o item já foi publicado no ciclo em que está; o ciclo novo aberto por retificação ainda não foi.</summary>
    internal Task<Result<bool>> JaPublicadoAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken) =>
        JaPublicadoAsync(processoSeletivoId, Chave(produtoId, vigente), vigente, cancellationToken);

    /// <summary>O mesmo, pela identidade que o item mantém entre versões.</summary>
    internal async Task<Result<bool>> JaPublicadoAsync(
        Guid processoSeletivoId, string itemDoEdital, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        return lidos.IsSuccess
            ? Result<bool>.Success(lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(itemDoEdital)).EstaPublicado)
            : Result<bool>.Failure(lidos.Error!);
    }

    /// <summary>A identidade que o item mantém entre versões.</summary>
    internal static string Chave(Guid produtoId, ConfiguracaoVigente vigente) =>
        IdentidadeDoItemDoEdital.Dos(vigente.Configuracao.Cronograma.CronogramaFases, vigente.Configuracao.Avaliacao.Etapas)[produtoId].Chave;
}

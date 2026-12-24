namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Responde se o resultado preliminar da classificação já foi publicado no ciclo vigente (UNI-REQ-0281).</summary>
/// <remarks>
/// A falha ao ler os ciclos é devolvida como falha: nunca se responde "não publicado" por não ter conseguido ler. A leitura não trava o processo:
/// quem grava com base na resposta trava antes de chamar.
/// </remarks>
public sealed class ConferenciaDoPreliminarDaClassificacao(LeituraDosCiclosDosItens ciclos)
{
    public async Task<Result<bool>> JaPublicadoAsync(
        Guid processoSeletivoId, int numeroDaVersaoVigente, ConfiguracaoPublicada configuracao, CancellationToken cancellationToken)
    {
        IReadOnlyList<IdentidadeDoItemDoEdital> preliminares = ProjecaoDosProdutosPrevistos.PreliminaresDaClassificacao(configuracao);
        if (preliminares.Count == 0)
        {
            return Result<bool>.Success(false);
        }

        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, numeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);

        return lidos.IsFailure
            ? Result<bool>.Failure(lidos.Error!)
            : Result<bool>.Success(preliminares.Any(item => lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(item.Chave)).EstaPublicado));
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Responde qual ato e qual cálculo da classificação valem hoje para um item do edital (ADR-0196).</summary>
/// <remarks>
/// A falha ao ler os ciclos do item é devolvida como falha: nunca se responde "não publicado" por não ter conseguido ler. A leitura não trava o
/// processo: quem grava com base na resposta trava antes de chamar.
/// </remarks>
public sealed class LeituraDoResultadoPublicado(LeituraDosCiclosDosItens ciclos, IPublicacoesDoCalculoRepository publicacoes)
{
    public async Task<Result<ResultadoPublicadoDoItem>> LerAsync(
        Guid processoSeletivoId, IdentidadeDoItemDoEdital item, int numeroDaVersaoVigente, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, numeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);

        return lidos.IsFailure
            ? Result<ResultadoPublicadoDoItem>.Failure(lidos.Error!)
            : Result<ResultadoPublicadoDoItem>.Success(await DoAtoVigenteAsync(lidos.Value!, item, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ResultadoPublicadoDoItem> DoAtoVigenteAsync(CiclosDosItensDoEdital lidos, IdentidadeDoItemDoEdital item, CancellationToken cancellationToken)
    {
        if (lidos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(item.Chave)).Publicacao is not { } original)
        {
            return new ResultadoPublicadoDoItem.NaoPublicado();
        }

        Guid atoVigente = lidos.Cadeias.Correcoes.CadeiaDaPublicacao(original)[^1].Id;

        return await publicacoes.ObterDoAtoAsync(atoVigente, cancellationToken).ConfigureAwait(false) is { } publicacao
            ? new ResultadoPublicadoDoItem.ComCalculo(atoVigente, publicacao.CalculoId)
            : new ResultadoPublicadoDoItem.SemCalculo(atoVigente);
    }
}

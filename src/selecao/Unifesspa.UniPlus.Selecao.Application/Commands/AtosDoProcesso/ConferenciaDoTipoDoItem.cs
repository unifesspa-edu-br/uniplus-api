namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Abstractions;

using Domain.Errors;

using ProcessosSeletivos;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>O tipo de ato com que um item do edital sai: o do catálogo no dia, classificado como a versão publicada o congelou.</summary>
public sealed class ConferenciaDoTipoDoItem(ConferenciaDoTipoDeAto tipos)
{
    /// <summary>
    /// O tipo do item no dia da publicação: vigora no catálogo e não congela configuração. O catálogo diz se o
    /// tipo existe e o seu nome; se ele congela, se é resultado e se é único, diz a versão publicada do edital.
    /// </summary>
    internal async Task<Result<TipoAtoPublicadoView>> TipoAsync(
        ProjecaoDosProdutosPrevistos.Declarado produto,
        IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados,
        DateOnly diaDaPublicacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(produto);
        ArgumentNullException.ThrowIfNull(tiposCongelados);

        Result<TipoAtoPublicadoView> vigente = await tipos
            .VigenteAsync(produto.AtoCodigo, diaDaPublicacao, cancellationToken)
            .ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return vigente;
        }

        return Classificar(vigente.Value!, produto, tiposCongelados);
    }

    private static Result<TipoAtoPublicadoView> Classificar(
        TipoAtoPublicadoView vigente, ProjecaoDosProdutosPrevistos.Declarado produto,
        IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados)
    {
        TipoDeAtoCongelado congelado = ClassificacaoCongelada(produto, tiposCongelados);
        TipoAtoPublicadoView tipo = vigente with
        {
            CongelaConfiguracao = congelado.CongelaConfiguracao,
            UnicoPorObjeto = congelado.UnicoPorObjeto,
            EhResultado = congelado.EhResultado,
        };
        return tipo.CongelaConfiguracao
            ? Result<TipoAtoPublicadoView>.Failure(new DomainError(
                AtoDoProcessoErrorCodes.TipoCongelaConfiguracao,
                "O tipo de ato congela configuração e só se publica com a publicação ou a retificação do edital — o item do edital não altera a configuração do processo."))
            : Result<TipoAtoPublicadoView>.Success(tipo);
    }

    private static TipoDeAtoCongelado ClassificacaoCongelada(
        ProjecaoDosProdutosPrevistos.Declarado produto, IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados) =>
        tiposCongelados.TryGetValue(produto.AtoCodigo, out TipoDeAtoCongelado? congelado)
            ? congelado
            : throw new InvalidOperationException(
                "A versão publicada declara o item sem congelar a classificação do tipo; o envelope lido garante uma entrada por tipo declarado.");
}

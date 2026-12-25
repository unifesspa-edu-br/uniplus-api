namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Errors;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ValueObjects;

using Queries.ProdutosPrevistos;

using Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>O item que o ato de convocação cumpre, com o tipo do ato e a sigla da unidade em nome de quem ele sai.</summary>
internal sealed record ItemDaConvocacaoConferido(IdentidadeDoItemDoEdital Item, TipoAtoPublicadoView Tipo, string Orgao);

/// <summary>
/// Acha, na versão vigente do edital, o item que o ato de convocação da chamada cumpre: o único da fase que não é
/// preliminar nem definitivo.
/// </summary>
public sealed class ConferenciaDoItemDaConvocacao(ConfiguracaoVigenteDoProcesso configuracoes, ConferenciaDoTipoDoItem tipos)
{
    internal async Task<Result<ItemDaConvocacaoConferido>> ConferirAsync(
        Guid processoSeletivoId, Guid faseId, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracoes
            .LerFaseAsync(processoSeletivoId, faseId, instante.Instante, cancellationToken).ConfigureAwait(false);

        return lida.IsFailure
            ? Result<ItemDaConvocacaoConferido>.ValidationFailure(lida.Errors)
            : await ConferirNaFaseAsync(lida.Value.Vigente, lida.Value.Fase, instante.Dia, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ItemDaConvocacaoConferido>> ConferirNaFaseAsync(
        ConfiguracaoVigente vigente, FaseCronograma fase, DateOnly dia, CancellationToken cancellationToken)
    {
        IReadOnlyList<ProdutoDaFase> itens = ItensDaConvocacao.DeclaradosPor(fase);

        return itens.Count == 1
            ? await ConferirTipoAsync(vigente, fase, itens[0], dia, cancellationToken).ConfigureAwait(false)
            : Result<ItemDaConvocacaoConferido>.Failure(RecusaDaDeclaracao(itens.Count));
    }

    private async Task<Result<ItemDaConvocacaoConferido>> ConferirTipoAsync(
        ConfiguracaoVigente vigente, FaseCronograma fase, ProdutoDaFase item, DateOnly dia, CancellationToken cancellationToken)
    {
        Result<TipoAtoPublicadoView> tipo = await tipos
            .TipoAsync(ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, item.Id)!, vigente.TiposDeAto, dia, cancellationToken)
            .ConfigureAwait(false);

        return tipo.IsFailure
            ? Result<ItemDaConvocacaoConferido>.ValidationFailure(tipo.Errors)
            : Result<ItemDaConvocacaoConferido>.Success(new(
                IdentidadeDoItemDoEdital.DaFase(fase, item), tipo.Value!, SiglaDaUnidade(fase)));
    }

    private static string SiglaDaUnidade(FaseCronograma fase) =>
        fase.UnidadeResponsavel?.Sigla
            ?? throw new InvalidOperationException(
                "A versão publicada não traz a unidade da fase, embora a conferência de acesso, feita com o processo bloqueado, a tenha encontrado.");

    private static DomainError RecusaDaDeclaracao(int quantidade) =>
        quantidade == 0
            ? new(AtoDoProcessoErrorCodes.ConvocacaoNaoDeclarada,
                "O edital não prevê, nesta fase, o ato de convocação da chamada. Retifique o edital e inclua na fase uma publicação sem papel preliminar nem definitivo.")
            : new(AtoDoProcessoErrorCodes.ConvocacaoDeclaradaMaisDeUmaVez,
                "O edital prevê, nesta fase, mais de uma publicação sem papel preliminar nem definitivo, e o sistema não tem como saber qual é o ato de convocação da chamada. Retifique o edital e deixe só uma.");
}

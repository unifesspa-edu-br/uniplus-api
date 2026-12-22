namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A fase que declara a regra de homologação, a ocorrência do item que recebe a divulgação e o ciclo vigente desse item.</summary>
/// <param name="Ocorrencia">O item do edital e o ciclo a que a homologação se refere.</param>
/// <param name="Configuracao">A versão da configuração em que a fase foi lida.</param>
/// <param name="Fase">A fase que declara a regra.</param>
/// <param name="PosicaoDaFase">A posição da fase no cronograma da versão.</param>
/// <param name="Ciclo">O ciclo vigente do item e suas publicações na versão lida.</param>
internal sealed record HomologacaoResolvida(
    OcorrenciaDoItemDoEdital Ocorrencia, ConfiguracaoVigente Configuracao, FaseCronograma Fase, int PosicaoDaFase, CicloVigenteDoItem Ciclo)
{
    internal RegraDeHomologacaoDasInscricoes Regra => Fase.RegraDeHomologacao!;
}

public sealed class ResolvedorDaOcorrenciaDaHomologacao(ConfiguracaoVigenteDoProcesso configuracoes, LeituraDosCiclosDosItens ciclos)
{
    private sealed record FaseComRegra(ConfiguracaoVigente Configuracao, FaseCronograma Fase, int Posicao);

    /// <summary>Resolve a homologação de uma ocorrência já conhecida: o item e o ciclo devem ser os da fase na versão.</summary>
    internal async Task<Result<HomologacaoResolvida>> ResolverAsync(OcorrenciaDoItemDoEdital ocorrencia, int numeroDaVersao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        Guid? faseId = IdentidadeDoItemDoEdital.LugarGravadoNaChave(ocorrencia.ItemDoEdital)?.TipoFaseOrigemId;
        Result<FaseComRegra> fase = await LerFaseAsync(ocorrencia.ProcessoSeletivoId, faseId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure) return Result<HomologacaoResolvida>.Failure(fase.Error!);
        if (!ChavesDoResultado(fase.Value!).Contains(ocorrencia.ItemDoEdital, StringComparer.Ordinal)) return Result<HomologacaoResolvida>.Failure(ItemForaDoResultado());
        Result<CicloVigenteDoItem> ciclo = await CicloVigenteAsync(ocorrencia.ProcessoSeletivoId, ocorrencia.ItemDoEdital, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ciclo.IsFailure) return Result<HomologacaoResolvida>.Failure(ciclo.Error!);
        return ciclo.Value!.Numero == ocorrencia.CicloDoItem ? Result<HomologacaoResolvida>.Success(Montar(ocorrencia, fase.Value!, ciclo.Value!))
            : Result<HomologacaoResolvida>.Failure(new DomainError(HomologacaoDasInscricoesErrorCodes.CicloNaoVigente,
                "O ciclo informado não é o vigente do item na versão apurada."));
    }

    /// <summary>
    /// Resolve a homologação a partir da fase: o item é o do resultado da regra que recebe a primeira divulgação, e o ciclo, o
    /// vigente desse item na versão.
    /// </summary>
    internal async Task<Result<HomologacaoResolvida>> ResolverDaFaseAsync(Guid processoSeletivoId, Guid tipoFaseOrigemId, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Result<FaseComRegra> fase = await LerFaseAsync(processoSeletivoId, tipoFaseOrigemId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure) return Result<HomologacaoResolvida>.Failure(fase.Error!);
        Result<string> item = ItemDaPrimeiraDivulgacao(fase.Value!);
        if (item.IsFailure) return Result<HomologacaoResolvida>.Failure(item.Error!);
        Result<CicloVigenteDoItem> ciclo = await CicloVigenteAsync(processoSeletivoId, item.Value!, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        return ciclo.IsFailure ? Result<HomologacaoResolvida>.Failure(ciclo.Error!)
            : Result<HomologacaoResolvida>.Success(Montar(OcorrenciaDoItemDoEdital.Criar(processoSeletivoId, item.Value!, ciclo.Value!.Numero), fase.Value!, ciclo.Value!));
    }

    private static HomologacaoResolvida Montar(OcorrenciaDoItemDoEdital ocorrencia, FaseComRegra fase, CicloVigenteDoItem ciclo) =>
        new(ocorrencia, fase.Configuracao, fase.Fase, fase.Posicao, ciclo);

    private async Task<Result<FaseComRegra>> LerFaseAsync(Guid processoSeletivoId, Guid? tipoFaseOrigemId, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerPorNumeroAsync(processoSeletivoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        return lida.IsFailure ? Result<FaseComRegra>.Failure(lida.Error!) : Localizar(tipoFaseOrigemId, lida.Value!);
    }

    private async Task<Result<CicloVigenteDoItem>> CicloVigenteAsync(Guid processoSeletivoId, string itemDoEdital, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure ? Result<CicloVigenteDoItem>.Failure(lidos.Error!)
            : Result<CicloVigenteDoItem>.Success(lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(itemDoEdital)));
    }

    private static Result<FaseComRegra> Localizar(Guid? tipoFaseOrigemId, ConfiguracaoVigente configuracao)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Configuracao.Cronograma.CronogramaFases;
        int posicao = -1;
        for (int i = 0; i < fases.Count; i++) if (fases[i].TipoFaseOrigemId == tipoFaseOrigemId) { posicao = i; break; }
        if (posicao < 0) return Result<FaseComRegra>.Failure(new DomainError(
            MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada, "A fase informada não existe nesta versão do processo."));
        return fases[posicao].RegraDeHomologacao is null ? Result<FaseComRegra>.Failure(new DomainError(
            HomologacaoDasInscricoesErrorCodes.FaseSemRegra, "A fase não declara regra de homologação das inscrições."))
            : Result<FaseComRegra>.Success(new(configuracao, fases[posicao], posicao));
    }

    private static ProdutoDaFase[] ProdutosDoResultado(FaseCronograma fase) =>
        [.. fase.Produtos.Where(produto => produto.AtoCodigo == fase.RegraDeHomologacao!.ResultadoAtoCodigo)];

    private static IEnumerable<string> ChavesDoResultado(FaseComRegra fase) =>
        ProdutosDoResultado(fase.Fase).Select(produto => IdentidadeDoItemDoEdital.DaFase(fase.Fase, produto).Chave);

    // O item que recebe a primeira divulgação é o preliminar que o cronograma declara para o resultado; sem preliminar, o definitivo.
    private static Result<string> ItemDaPrimeiraDivulgacao(FaseComRegra fase)
    {
        ProdutoDaFase[] produtos = ProdutosDoResultado(fase.Fase);
        IReadOnlyList<Guid> preliminares = produtos.Length == 0 ? [] : PreliminaresDaMateria.Esperados(fase.Configuracao.Configuracao, produtos[0].Id);
        ProdutoDaFase? item = produtos.FirstOrDefault(produto => preliminares.Contains(produto.Id)) ?? produtos.FirstOrDefault();
        return item is null ? Result<string>.Failure(new DomainError(HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado,
            "A fase não declara o resultado apontado pela regra de homologação das inscrições."))
            : Result<string>.Success(IdentidadeDoItemDoEdital.DaFase(fase.Fase, item).Chave);
    }

    private static DomainError ItemForaDoResultado() => new(HomologacaoDasInscricoesErrorCodes.ItemNaoCorrespondeAoResultado,
        "O item informado não é o resultado apontado pela regra de homologação da fase nesta versão.");
}

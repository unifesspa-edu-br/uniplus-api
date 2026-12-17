namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record HomologacaoResolvida(OcorrenciaDaHomologacao Ocorrencia, ConfiguracaoVigente Configuracao, FaseCronograma Fase, int PosicaoDaFase)
{
    internal RegraDeHomologacaoDasInscricoes Regra => Fase.RegraDeHomologacao!;
}

internal sealed class ResolvedorDaOcorrenciaDaHomologacao(ConfiguracaoVigenteDoProcesso configuracoes, LeituraDosCiclosDosItens ciclos)
{
    internal async Task<Result<HomologacaoResolvida>> ResolverAsync(OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        Result<ConfiguracaoVigente> lida = await configuracoes.LerPorNumeroAsync(ocorrencia.ProcessoSeletivoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<HomologacaoResolvida>.Failure(lida.Error!);
        Result<HomologacaoResolvida> homologacao = Localizar(ocorrencia, lida.Value!);
        if (homologacao.IsFailure) return homologacao;
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(ocorrencia.ProcessoSeletivoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<HomologacaoResolvida>.Failure(lidos.Error!);
        return lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(ocorrencia.ItemDoEdital)).Numero == ocorrencia.CicloDoItem
            ? homologacao : Result<HomologacaoResolvida>.Failure(new DomainError(HomologacaoDasInscricoesErrorCodes.CicloNaoVigente,
                "O ciclo informado não é o vigente do item na versão apurada."));
    }

    private static Result<HomologacaoResolvida> Localizar(OcorrenciaDaHomologacao ocorrencia, ConfiguracaoVigente configuracao)
    {
        Guid? faseId = IdentidadeDoItemDoEdital.LugarGravadoNaChave(ocorrencia.ItemDoEdital)?.TipoFaseOrigemId;
        IReadOnlyList<FaseCronograma> fases = configuracao.Configuracao.Cronograma.CronogramaFases;
        int posicao = -1;
        for (int i = 0; i < fases.Count; i++) if (fases[i].TipoFaseOrigemId == faseId) { posicao = i; break; }
        if (posicao < 0) return Result<HomologacaoResolvida>.Failure(new DomainError(
            MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada, "A fase informada não existe nesta versão do processo."));
        FaseCronograma fase = fases[posicao];
        if (fase.RegraDeHomologacao is null) return Result<HomologacaoResolvida>.Failure(new DomainError(
            HomologacaoDasInscricoesErrorCodes.FaseSemRegra, "A fase não declara regra de homologação das inscrições."));
        return ConferirResultado(ocorrencia, configuracao, fase, posicao);
    }

    private static Result<HomologacaoResolvida> ConferirResultado(OcorrenciaDaHomologacao ocorrencia, ConfiguracaoVigente configuracao, FaseCronograma fase, int posicao)
    {
        ProdutoDaFase[] produtos = [.. fase.Produtos.Where(p => p.AtoCodigo == fase.RegraDeHomologacao!.ResultadoAtoCodigo)];
        if (produtos.Length > 1) return Result<HomologacaoResolvida>.Failure(new DomainError(
            HomologacaoDasInscricoesErrorCodes.ResultadoNaoUnico, "A regra de homologação aponta mais de um produto da fase."));
        if (produtos.Length == 0) return Result<HomologacaoResolvida>.Failure(new DomainError(
            HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado, "A regra de homologação não aponta um produto da fase."));
        if (!string.Equals(IdentidadeDoItemDoEdital.DaFase(fase, produtos[0]).Chave, ocorrencia.ItemDoEdital, StringComparison.Ordinal))
            return Result<HomologacaoResolvida>.Failure(new DomainError(HomologacaoDasInscricoesErrorCodes.ItemNaoCorrespondeAoResultado,
                "O item informado não é o resultado apontado pela regra de homologação da fase nesta versão."));
        return Result<HomologacaoResolvida>.Success(new(ocorrencia, configuracao, fase, posicao));
    }
}

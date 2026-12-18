namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDaHomologacao(
    ResolvedorDaOcorrenciaDaHomologacao resolvedor, InscricoesDaApuracao inscricoes,
    ILeitorDaEvidenciaDoRetornoDoInep leitor) : IApuracaoDaHomologacao
{
    public async Task<Result<PropostasDaHomologacao>> ApurarAsync(OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao,
        IReadOnlyCollection<Guid>? inscricaoIds, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        Result<HomologacaoResolvida> resolvida = await resolvedor.ResolverAsync(ocorrencia, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (resolvida.IsFailure) return Result<PropostasDaHomologacao>.ValidationFailure(resolvida.Errors);
        Result<Guid?> etapa = RecusasDaRegraNaApuracao.Conferir(resolvida.Value!);
        Result<JanelaDaInscricao>? periodo = resolvida.Value!.Regra.TemConfirmacaoDoInep
            ? JanelaDaInscricao.Da(resolvida.Value.Configuracao.Configuracao, resolvida.Value.Configuracao.Dados) : null;
        FieldError[] recusas = [.. etapa.Errors, .. periodo?.Errors ?? []];
        if (recusas.Length > 0 && inscricaoIds is null) return Result<PropostasDaHomologacao>.ValidationFailure(recusas);
        Result<IReadOnlyList<Guid>> selecionadas = await inscricoes.SelecionarAsync(ocorrencia.ProcessoSeletivoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
        if (recusas.Length > 0 || selecionadas.IsFailure) return Result<PropostasDaHomologacao>.ValidationFailure([.. recusas, .. selecionadas.Errors]);
        return await ProporAsync(resolvida.Value!, etapa.Value, periodo?.Value, PosicoesPedidas(inscricaoIds, selecionadas.Value!), instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PropostasDaHomologacao>> ProporAsync(HomologacaoResolvida homologacao, Guid? etapa,
        JanelaDaInscricao? periodo, (Guid Id, int Posicao)[] selecionadas, DateTimeOffset instante, CancellationToken ct)
    {
        Guid[] ids = [.. selecionadas.Select(static inscricao => inscricao.Id)];
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> porId = await LerEvidenciasAsync(homologacao, etapa, periodo, ids, instante, ct).ConfigureAwait(false);
        Result<PropostaDaInscricao>[] propostas = [.. ids.Select(id => ProporInscricao(id, homologacao.Regra, porId))];
        FieldError[] recusas = [.. propostas.Select((proposta, indice) => (proposta, indice)).Where(static item => item.proposta.IsFailure)
            .Select(item => new FieldError($"inscricaoIds[{selecionadas[item.indice].Posicao}]", item.proposta.Error!))];
        return recusas.Length > 0 ? Result<PropostasDaHomologacao>.ValidationFailure(recusas)
            : Result<PropostasDaHomologacao>.Success(new(homologacao.Ocorrencia, homologacao.Configuracao.NumeroDaVersao, [.. propostas.Select(static proposta => proposta.Value!)]));
    }

    private async Task<Dictionary<Guid, EvidenciasDaInscricaoDoInep>> LerEvidenciasAsync(HomologacaoResolvida homologacao, Guid? etapa,
        JanelaDaInscricao? periodo, Guid[] ids, DateTimeOffset instante, CancellationToken ct)
    {
        if (etapa is null) return [];
        IReadOnlyList<EvidenciasDaInscricaoDoInep> lidas = await leitor.LerAsync(new(homologacao.Ocorrencia.ProcessoSeletivoId,
            etapa.Value, periodo!, instante, EdicoesDaRegra(homologacao.Regra), ids), ct).ConfigureAwait(false);
        return lidas.ToDictionary(static item => item.InscricaoId);
    }

    // A posição de cada inscrição selecionada no pedido, para a recusa apontar o campo que o chamador enviou.
    private static (Guid Id, int Posicao)[] PosicoesPedidas(IReadOnlyCollection<Guid>? pedidos, IReadOnlyList<Guid> selecionadas)
    {
        Dictionary<Guid, int> primeiraPosicao = [];
        int posicao = 0;
        foreach (Guid id in pedidos ?? selecionadas) primeiraPosicao.TryAdd(id, posicao++);
        return [.. selecionadas.Select(id => (id, primeiraPosicao[id]))];
    }

    private static string[] EdicoesDaRegra(RegraDeHomologacaoDasInscricoes regra) =>
        [.. regra.CondicoesDoInep().Select(static item => item.Condicao.EdicaoDoExame.ToString(CultureInfo.InvariantCulture)).Distinct(StringComparer.Ordinal)];

    private static Result<PropostaDaInscricao> ProporInscricao(Guid id, RegraDeHomologacaoDasInscricoes regra,
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> evidencias)
    {
        if (regra.TemConfirmacaoDoInep && !evidencias.ContainsKey(id)) return Result<PropostaDaInscricao>.Failure(new DomainError(
            HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "A evidência do retorno do INEP não foi lida para a inscrição."));
        IReadOnlyList<EvidenciaDoRetornoDoInep> lidas = evidencias.GetValueOrDefault(id)?.Evidencias ?? [];
        return TemTodasAsEdicoes(regra, lidas) ? Result<PropostaDaInscricao>.Success(ApuracaoDaRegraDeHomologacao.Propor(id, regra, EntradasDaRegra(regra, lidas)))
            : Result<PropostaDaInscricao>.Failure(new DomainError(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida,
                "A evidência do retorno do INEP de uma edição exigida pela regra não foi lida para a inscrição."));
    }

    private static bool TemTodasAsEdicoes(RegraDeHomologacaoDasInscricoes regra, IReadOnlyList<EvidenciaDoRetornoDoInep> lidas) =>
        regra.CondicoesDoInep().All(item => lidas.Any(evidencia => evidencia.EdicaoDoExame == item.Condicao.EdicaoDoExame));

    private static IReadOnlyList<IReadOnlyList<EntradaDaCondicao>> EntradasDaRegra(RegraDeHomologacaoDasInscricoes regra, IReadOnlyList<EvidenciaDoRetornoDoInep> lidas) =>
        [.. regra.Alternativas.Select(alternativa => (IReadOnlyList<EntradaDaCondicao>)[.. alternativa.Condicoes.Select(condicao =>
            new EntradaDaCondicao(Ternario.Verdadeiro, lidas.First(evidencia => evidencia.EdicaoDoExame == condicao.EdicaoDoExame)))])];
}

namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDaHomologacao(
    ResolvedorDaOcorrenciaDaHomologacao resolvedor, InscricoesDaApuracao inscricoes,
    ILeitorDaEvidenciaDoRetornoDoInep leitor, TimeProvider relogio) : IApuracaoDaHomologacao
{
    public async Task<Result<PropostasDaHomologacao>> ApurarAsync(OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao,
        IReadOnlyCollection<Guid>? inscricaoIds, CancellationToken cancellationToken = default)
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
        return await ProporAsync(resolvida.Value!, numeroDaVersao, etapa.Value, periodo?.Value, selecionadas.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PropostasDaHomologacao>> ProporAsync(HomologacaoResolvida homologacao, int versao,
        Guid? etapa, JanelaDaInscricao? periodo, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias = [];
        if (etapa is not null)
        {
            string[] edicoes = [.. homologacao.Regra.CondicoesDoInep()
                .Select(static item => item.Condicao.EdicaoDoExame.ToString(CultureInfo.InvariantCulture)).Distinct(StringComparer.Ordinal)];
            evidencias = await leitor.LerAsync(new(homologacao.Ocorrencia.ProcessoSeletivoId, etapa.Value, periodo!,
                relogio.GetUtcNow(), edicoes, ids), ct).ConfigureAwait(false);
        }
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> porId = evidencias.ToDictionary(static item => item.InscricaoId);
        PropostaDaInscricao[] propostas = [.. ids.Select(id => ProporInscricao(id, homologacao, porId))];
        return Result<PropostasDaHomologacao>.Success(new(homologacao.Ocorrencia, versao, propostas));
    }

    private static PropostaDaInscricao ProporInscricao(Guid id, HomologacaoResolvida homologacao,
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> evidencias)
    {
        IReadOnlyList<IReadOnlyList<EntradaDaCondicao>> entradas = [.. homologacao.Regra.Alternativas.Select(alternativa =>
            (IReadOnlyList<EntradaDaCondicao>)[.. alternativa.Condicoes.Select(condicao => new EntradaDaCondicao(Ternario.Verdadeiro,
                evidencias[id].Evidencias.Single(e => e.EdicaoDoExame == condicao.EdicaoDoExame)))])];
        return ApuracaoDaRegraDeHomologacao.Propor(id, homologacao.Regra, entradas);
    }
}

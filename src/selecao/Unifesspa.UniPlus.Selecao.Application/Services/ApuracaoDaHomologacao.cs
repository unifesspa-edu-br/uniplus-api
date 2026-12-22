namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDaHomologacao(
    ResolvedorDaOcorrenciaDaHomologacao resolvedor, InscricoesDaApuracao inscricoes,
    ILeitorDaEvidenciaDoRetornoDoInep leitor, ApuracaoDoEnquadramento enquadramentos, ConfirmacaoDoConflitoPendente confirmacao) : IApuracaoDaHomologacao
{
    public async Task<Result<PropostasDaHomologacao>> ApurarAsync(OcorrenciaDoItemDoEdital ocorrencia, int numeroDaVersao,
        IReadOnlyCollection<Guid>? inscricaoIds, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        Result<ResultadoDaApuracao> resultado = await ApurarNucleoAsync(ocorrencia, numeroDaVersao, inscricaoIds, instante, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<PropostasDaHomologacao>.ValidationFailure(resultado.Errors);
        FieldError[] recusas = [.. resultado.Value!.Inscricoes.Where(static item => item.Proposta.IsFailure)
            .SelectMany(static item => item.Proposta.Errors.Select(recusa => new FieldError($"inscricaoIds[{item.Posicao}]", recusa.Error)))];
        return recusas.Length > 0 ? Result<PropostasDaHomologacao>.ValidationFailure(recusas)
            : Result<PropostasDaHomologacao>.Success(resultado.Value.Propostas());
    }

    public async Task<Result<ApuracaoParcialDaHomologacao>> ApurarComRecusasPorInscricaoAsync(OcorrenciaDoItemDoEdital ocorrencia,
        int numeroDaVersao, IReadOnlyCollection<Guid>? inscricaoIds, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        Result<ResultadoDaApuracao> resultado = await ApurarNucleoAsync(ocorrencia, numeroDaVersao, inscricaoIds, instante, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<ApuracaoParcialDaHomologacao>.ValidationFailure(resultado.Errors);
        InscricaoNaoApurada[] recusas = [.. resultado.Value!.Inscricoes.Where(static item => item.Proposta.IsFailure)
            .Select(static item => new InscricaoNaoApurada(item.Id, item.Proposta.Error!))];
        return Result<ApuracaoParcialDaHomologacao>.Success(new(resultado.Value.Propostas(), recusas));
    }

    private async Task<Result<ResultadoDaApuracao>> ApurarNucleoAsync(OcorrenciaDoItemDoEdital ocorrencia, int numeroDaVersao,
        IReadOnlyCollection<Guid>? inscricaoIds, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<HomologacaoResolvida> resolvida = await resolvedor.ResolverAsync(ocorrencia, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (resolvida.IsFailure) return Result<ResultadoDaApuracao>.ValidationFailure(resolvida.Errors);
        Result<Guid?> etapa = RecusasDaRegraNaApuracao.Conferir(resolvida.Value!);
        Result<JanelaDaInscricao>? periodo = resolvida.Value!.Regra.TemConfirmacaoDoInep
            ? JanelaDaInscricao.Da(resolvida.Value.Configuracao.Configuracao, resolvida.Value.Configuracao.Dados) : null;
        FieldError[] recusas = [.. etapa.Errors, .. periodo?.Errors ?? []];
        if (recusas.Length > 0 && inscricaoIds is null) return Result<ResultadoDaApuracao>.ValidationFailure(recusas);
        Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>> selecionadas = await inscricoes.SelecionarAsync(ocorrencia.ProcessoSeletivoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
        if (recusas.Length > 0 || selecionadas.IsFailure) return Result<ResultadoDaApuracao>.ValidationFailure([.. recusas, .. selecionadas.Errors]);
        return await ProporAsync(resolvida.Value!, new(etapa.Value, periodo?.Value, instante), selecionadas.Value!, inscricaoIds, cancellationToken).ConfigureAwait(false);
    }

    private sealed record LeituraDaEvidencia(Guid? Etapa, JanelaDaInscricao? Periodo, DateTimeOffset Instante);

    private sealed record ResultadoDaInscricao(Guid Id, int Posicao, Result<PropostaDaInscricao> Proposta);

    private sealed record ResultadoDaApuracao(HomologacaoResolvida Homologacao, ResultadoDaInscricao[] Inscricoes,
        IReadOnlyList<DadoCalculadoAGravar> Calculados)
    {
        public PropostasDaHomologacao Propostas() => new(Homologacao.Ocorrencia, Homologacao.Configuracao.NumeroDaVersao,
            [.. Inscricoes.Where(static item => item.Proposta.IsSuccess).Select(static item => item.Proposta.Value!)], Calculados);
    }

    private async Task<Result<ResultadoDaApuracao>> ProporAsync(HomologacaoResolvida homologacao, LeituraDaEvidencia evidencia,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> selecionadas, IReadOnlyCollection<Guid>? pedidas, CancellationToken ct)
    {
        Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>> enquadrados = await enquadramentos.ApurarAsync(homologacao, selecionadas, ct).ConfigureAwait(false);
        if (enquadrados.IsFailure) return Result<ResultadoDaApuracao>.ValidationFailure(enquadrados.Errors);
        (Guid Id, int Posicao)[] posicoes = PosicoesPedidas(pedidas, [.. selecionadas.Select(static inscricao => inscricao.Id)]);
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> porId = await LerEvidenciasAsync(homologacao, evidencia, [.. posicoes.Select(static item => item.Id)], ct).ConfigureAwait(false);
        ResultadoDaInscricao[] propostas = [.. posicoes.Select(item =>
            new ResultadoDaInscricao(item.Id, item.Posicao, ProporInscricao(item.Id, homologacao.Regra, porId, enquadrados.Value![item.Id])))];
        HashSet<Guid> apuradas = propostas.Where(static item => item.Proposta.IsSuccess).Select(static item => item.Id).ToHashSet();
        DadoCalculadoAGravar[] calculados = [.. enquadrados.Value!.Where(item => apuradas.Contains(item.Key))
            .SelectMany(static item => item.Value.Value!.CalculadosAGravar)];
        return Result<ResultadoDaApuracao>.Success(new(homologacao, propostas, calculados));
    }

    private async Task<Dictionary<Guid, EvidenciasDaInscricaoDoInep>> LerEvidenciasAsync(HomologacaoResolvida homologacao,
        LeituraDaEvidencia evidencia, Guid[] ids, CancellationToken ct)
    {
        if (evidencia.Etapa is null) return [];
        IReadOnlyList<EvidenciasDaInscricaoDoInep> lidas = await leitor.LerAsync(new(homologacao.Ocorrencia.ProcessoSeletivoId,
            evidencia.Etapa.Value, evidencia.Periodo!, evidencia.Instante, EdicoesDaRegra(homologacao.Regra), ids), ct).ConfigureAwait(false);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> confirmadas = await confirmacao.ConfirmarAsync(lidas, homologacao.Configuracao.Configuracao,
            homologacao.Ocorrencia.ProcessoSeletivoId, evidencia.Etapa.Value, ct).ConfigureAwait(false);
        return confirmadas.ToDictionary(static item => item.InscricaoId);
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

    // A recusa do enquadramento e as da evidência são independentes e vêm juntas; a proposta só sai sem nenhuma delas.
    private static Result<PropostaDaInscricao> ProporInscricao(Guid id, RegraDeHomologacaoDasInscricoes regra,
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> evidencias, Result<EnquadramentoDaInscricao> enquadramento)
    {
        IReadOnlyList<EvidenciaDoRetornoDoInep> lidas = evidencias.GetValueOrDefault(id)?.Evidencias ?? [];
        DomainError[] recusas = [.. enquadramento.IsFailure ? [enquadramento.Error!] : Array.Empty<DomainError>(), .. RecusasDaEvidencia(id, regra, evidencias, lidas)];
        return recusas.Length > 0 ? Result<PropostaDaInscricao>.ValidationFailure([.. recusas.Select(static recusa => new FieldError(null, recusa))])
            : Result<PropostaDaInscricao>.Success(ApuracaoDaRegraDeHomologacao.Propor(id, regra, EntradasDaRegra(regra, lidas, enquadramento.Value!)));
    }

    private static IEnumerable<DomainError> RecusasDaEvidencia(Guid id, RegraDeHomologacaoDasInscricoes regra,
        Dictionary<Guid, EvidenciasDaInscricaoDoInep> evidencias, IReadOnlyList<EvidenciaDoRetornoDoInep> lidas)
    {
        if (regra.TemConfirmacaoDoInep && !evidencias.ContainsKey(id)) return [new DomainError(
            HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "A evidência do retorno do INEP não foi lida para a inscrição.")];
        return TemTodasAsEdicoes(regra, lidas) ? [] : [new DomainError(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida,
            "A evidência do retorno do INEP de uma edição exigida pela regra não foi lida para a inscrição.")];
    }

    private static bool TemTodasAsEdicoes(RegraDeHomologacaoDasInscricoes regra, IReadOnlyList<EvidenciaDoRetornoDoInep> lidas) =>
        regra.CondicoesDoInep().All(item => lidas.Any(evidencia => evidencia.EdicaoDoExame == item.Condicao.EdicaoDoExame));

    private static IReadOnlyList<IReadOnlyList<EntradaDaCondicao>> EntradasDaRegra(RegraDeHomologacaoDasInscricoes regra,
        IReadOnlyList<EvidenciaDoRetornoDoInep> lidas, EnquadramentoDaInscricao enquadramento) =>
        [.. regra.Alternativas.Select((alternativa, indice) => (IReadOnlyList<EntradaDaCondicao>)[.. alternativa.Condicoes.Select((condicao, posicao) =>
            new EntradaDaCondicao(enquadramento.PorCondicao[indice][posicao], lidas.First(evidencia => evidencia.EdicaoDoExame == condicao.EdicaoDoExame)))])];
}

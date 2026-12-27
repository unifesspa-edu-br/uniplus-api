namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Quem recorreu e o que foi contestado, para a banca reconhecer o julgamento.</summary>
internal sealed record QuemRecorreu(string NumeroInscricao, string? Nome, AnaliseContestadaDto AnaliseContestada)
{
    // A impressão padrão do registro levaria o número e o nome aos logs.
    public override string ToString() => nameof(QuemRecorreu);
}

/// <summary>
/// O que as consultas de julgamento só mostram depois do acesso decidido e registrado: quem recorreu e, no julgamento
/// consultado, as justificativas da decisão e da última devolução, sem autoria. Chame só depois de
/// <see cref="AcessoAoJulgamentoDaBanca"/> ter registrado o acesso (ADR-0153).
/// </summary>
public sealed partial class DadosProtegidosDoJulgamento(
    INumerosDasInscricoes numeros, IIdentificacaoDasInscricoes identificacao, IChamadasPublicadasReader chamadas,
    MontagemDaAtuacaoNoJulgamento montagem, ICifradorDeTextoSensivel cifrador,
    LeituraDoContextoDasNotas leituraDasNotas, ILogger<DadosProtegidosDoJulgamento> logger)
{
    internal async Task<JulgamentoDeRecursoParaABancaDto> IncluirEdicoesDasNotasAsync(
        JulgamentoDeRecursoParaABancaDto consulta, JulgamentoDeRecurso julgamento, DateTimeOffset instante, CancellationToken ct)
    {
        if (!EdicoesQueAceitamNota.TipoAceita(julgamento.TipoDeDecisao)) return consulta;
        Result<ContextoDasNotasDaProposta> resultado = await leituraDasNotas
            .LerAsync(julgamento.ProcessoSeletivoId, julgamento.InscricaoId, instante, ct).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            RegistrarFalha(logger, julgamento.ProcessoSeletivoId, julgamento.Id, resultado.Error!.Code);
            return consulta with { ImpedimentoDasNotas = new(resultado.Error.Code, resultado.Error.Message) };
        }
        return IncluirEdicoes(consulta, resultado.Value!);
    }

    private static JulgamentoDeRecursoParaABancaDto IncluirEdicoes(JulgamentoDeRecursoParaABancaDto consulta, ContextoDasNotasDaProposta contexto)
    {
        DomainError? impedimento = contexto.Impedimento;
        if (impedimento?.Code == JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota) return consulta;
        if (contexto.EdicoesIndicadas.Count == 0) return consulta;
        if (impedimento is not null) return consulta with { ImpedimentoDasNotas = new ImpedimentoDoAtoDto(impedimento.Code, impedimento.Message) };
        EdicaoQueAceitaNotaDto[] edicoes = [.. contexto.EdicoesIndicadas
            .Where(e => EdicoesQueAceitamNota.Aceita(contexto, e.Codigo))
            .Select(e => new EdicaoQueAceitaNotaDto(e.Codigo, EdicoesQueAceitamNota.ExigeCincoAreas(contexto, e.Codigo)))];
        return edicoes.Length == 0 ? consulta : consulta with { EdicoesDoEnemQueAceitamNota = edicoes };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falha ao ler o contexto das notas do julgamento {JulgamentoId} do processo {ProcessoId}: {Codigo}.")]
    private static partial void RegistrarFalha(ILogger logger, Guid processoId, Guid julgamentoId, string codigo);

    /// <summary>
    /// Por julgamento, o número e o nome de quem recorreu e a análise contestada. Os julgamentos precisam vir com os
    /// encaminhamentos.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, QuemRecorreu>> LerQuemRecorreuAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        if (julgamentos.Count == 0) { return new Dictionary<Guid, QuemRecorreu>(); }

        Guid[] inscricoes = [.. julgamentos.Select(static julgamento => julgamento.InscricaoId).Distinct()];
        IReadOnlyDictionary<Guid, string> daInscricao = await numeros.LerAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = await identificacao.LerNomesAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, AnaliseContestadaDto> analises = await LerAnalisesAsync(processoSeletivoId, julgamentos, cancellationToken).ConfigureAwait(false);
        return julgamentos.ToDictionary(static julgamento => julgamento.Id, julgamento => new QuemRecorreu(
            daInscricao[julgamento.InscricaoId], nomes.GetValueOrDefault(julgamento.InscricaoId), analises[julgamento.Id]));
    }

    /// <summary>Junta à consulta a decisão do recurso e a última devolução.</summary>
    internal async Task<JulgamentoDeRecursoParaABancaDto> IncluirDecisaoEDevolucaoAsync(
        JulgamentoDeRecursoParaABancaDto consulta, JulgamentoDeRecurso julgamento, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivosDaVersao,
        CancellationToken cancellationToken) => consulta with
        {
            DecisaoDoRecurso = await DecisaoAsync(julgamento, motivosDaVersao, cancellationToken).ConfigureAwait(false),
            UltimaDevolucao = await DevolucaoAsync(julgamento, cancellationToken).ConfigureAwait(false),
        };

    private async Task<IReadOnlyDictionary<Guid, AnaliseContestadaDto>> LerAnalisesAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> nomes = await montagem
            .ListarNomesDasAnalisesAsync(processoSeletivoId, julgamentos, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> numerosDasChamadas = await LerNumerosDasChamadasAsync(processoSeletivoId, julgamentos, cancellationToken)
            .ConfigureAwait(false);
        return julgamentos.ToDictionary(static julgamento => julgamento.Id, julgamento => new AnaliseContestadaDto(
            nomes[julgamento.Id],
            julgamento.ChamadaId is { } chamadaId ? new(chamadaId, numerosDasChamadas[chamadaId]) : null));
    }

    private async Task<IReadOnlyDictionary<Guid, int>> LerNumerosDasChamadasAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> julgamentos, CancellationToken cancellationToken) =>
        julgamentos.All(static julgamento => julgamento.ChamadaId is null)
            ? new Dictionary<Guid, int>()
            : (await chamadas.DoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false))
                .ToDictionary(static chamada => chamada.ChamadaId, static chamada => chamada.Numero);

    private async Task<DecisaoDoRecursoDto?> DecisaoAsync(JulgamentoDeRecurso julgamento,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivosDaVersao, CancellationToken cancellationToken)
    {
        if (julgamento.Decisao is not { } decisao) { return null; }
        MotivoDeDecisaoDoProcesso motivo = motivosDaVersao.Single(motivo => motivo.MotivoDeDecisaoOrigemId == decisao.MotivoId
            && motivo.Tipo == julgamento.Contestada.TipoDeDecisao && motivo.Lugar == julgamento.Contestada.Lugar);
        return new(
            CodigoComRotulo<SentidoDoMotivo>.De(decisao.Sentido),
            new(motivo.MotivoDeDecisaoOrigemId, motivo.Descricao),
            (await cifrador.DecifrarAsync(decisao.Justificativa, cancellationToken).ConfigureAwait(false)).ParaTexto(),
            decisao.DecididaEm,
            decisao.ItensDoEdital.Count > 0 ? decisao.ItensDoEdital : null);
    }

    private async Task<DevolucaoDaPropostaNoJulgamentoDto?> DevolucaoAsync(
        JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        julgamento.UltimaDevolucao is { } devolucao
            ? new((await cifrador.DecifrarAsync(devolucao.Justificativa, cancellationToken).ConfigureAwait(false)).ParaTexto(),
                devolucao.DevolvidaEm)
            : null;
}

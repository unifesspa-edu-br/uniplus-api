namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Encaminha à banca os julgamentos em curso, sem confirmar a transação. O que já tem banca continua com ela, mesmo que o edital
/// passe a indicar outra; o que não tem vai à única banca que a configuração vigente permite, ou aguarda. Chame com o processo
/// travado e depois de reunir os recursos: a configuração e os prazos são os lidos agora.
/// </summary>
public sealed partial class EncaminhamentoDosRecursos(
    IJulgamentosDeRecurso julgamentos,
    IPrazoDeRecursoRepository prazos,
    ConfiguracaoVigenteDoProcesso vigentes,
    TimeProvider relogio,
    ILogger<EncaminhamentoDosRecursos> logger)
{
    /// <param name="autoria">Quem encaminhou; nula quando o encaminhamento é do sistema.</param>
    public async Task EncaminharAsync(
        Guid processoSeletivoId, IReadOnlyList<JulgamentoDeRecurso> emCurso, AutoriaDoRegistro? autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(emCurso);
        if (emCurso.Count == 0) { return; }

        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes = await LerPrazosAsync(emCurso, cancellationToken).ConfigureAwait(false);
        bool algumSemBanca = emCurso.Any(static julgamento => julgamento.EncaminhamentoAtual is null);
        ConfiguracaoPublicada? vigente = algumSemBanca ? await LerVigenteAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false) : null;
        foreach (JulgamentoDeRecurso julgamento in emCurso)
        {
            if (BancaPara(julgamento, vigente) is not { } banca) { continue; }
            Encaminhar(julgamento, banca, VersaoDoUltimoPrazo(julgamento, prazoDasDecisoes), autoria, instante);
            await julgamentos.PrepararGravacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }
    }

    private Task<IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida>> LerPrazosAsync(
        IReadOnlyList<JulgamentoDeRecurso> emCurso, CancellationToken cancellationToken) => prazos.ObterPrazosDasDecisoesAsync(
            [.. emCurso.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)], cancellationToken);

    private Guid? BancaPara(JulgamentoDeRecurso julgamento, ConfiguracaoPublicada? vigente)
    {
        if (julgamento.EncaminhamentoAtual is { } atual) { return atual.BancaId; }

        IReadOnlyList<Guid> possiveis = vigente is null
            ? []
            : EscolhaDaBancaDoRecurso.BancasPossiveis(
                vigente.Cronograma, vigente.Avaliacao, vigente.Vagas.ModalidadesOferecidas, julgamento.Contestada);
        if (possiveis.Count == 1) { return possiveis[0]; }

        LogSemEncaminhamento(logger, julgamento.ProcessoSeletivoId, julgamento.Id, possiveis.Count == 0 ? "nenhuma banca apta" : "mais de uma banca apta");
        return null;
    }

    private static void Encaminhar(JulgamentoDeRecurso julgamento, Guid banca, Guid versaoRegente, AutoriaDoRegistro? autoria, DateTimeOffset instante)
    {
        Result<EncaminhamentoDoRecurso> encaminhamento = julgamento.Encaminhar(banca, versaoRegente, autoria, instante);
        if (encaminhamento.IsFailure)
        {
            throw new InvalidOperationException($"O julgamento {julgamento.Id} não pôde ser encaminhado ({encaminhamento.Error?.Code}).");
        }
    }

    // A versão que rege os motivos e a deliberação é a do último prazo em que se recorreu, e não a que indicou a banca. O
    // identificador da versão cresce com o tempo e desempata prazos com o mesmo fim.
    private static Guid VersaoDoUltimoPrazo(JulgamentoDeRecurso julgamento, IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes) =>
        julgamento.Recursos.Select(recurso => prazoDasDecisoes[recurso.DecisaoRecorridaId])
            .OrderBy(static prazo => prazo.FimExclusivo).ThenBy(static prazo => prazo.VersaoConfiguracaoId)
            .Last().VersaoConfiguracaoId;

    // Sem versão vigente nenhuma banca é apta. A versão que existe e não se deixa ler é defeito: a mensagem repete e fica na fila de erro.
    private async Task<ConfiguracaoPublicada?> LerVigenteAsync(Guid processoSeletivoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await vigentes.LerAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (lida.IsSuccess) { return lida.Value?.Configuracao; }

        string? codigo = lida.Error?.Code;
        return codigo is not null && codigo.EndsWith(".VigenteAusente", StringComparison.Ordinal)
            ? null
            : throw new InvalidOperationException($"A configuração vigente do processo {processoSeletivoId} não pôde ser lida ({codigo}).");
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Recurso sem encaminhamento no processo {ProcessoSeletivoId}: o julgamento {JulgamentoId} aguarda banca, {Motivo}")]
    private static partial void LogSemEncaminhamento(ILogger logger, Guid processoSeletivoId, Guid julgamentoId, string motivo);
}

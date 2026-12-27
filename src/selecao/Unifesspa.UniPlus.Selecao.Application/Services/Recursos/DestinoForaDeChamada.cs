namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que decide a banca do recurso contra decisão tomada fora de chamada: as bancas possíveis na configuração vigente e a versão do
/// último prazo, que rege o julgamento. As leituras são separadas para que quem encaminha trave as bancas entre elas e a escolha.
/// </summary>
public sealed class DestinoForaDeChamada(IPrazoDeRecursoRepository prazos, ConfiguracaoVigenteDoProcesso vigentes)
{
    internal Task<IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida>> LerPrazosAsync(
        IReadOnlyList<JulgamentoDeRecurso> emCurso, CancellationToken cancellationToken) => prazos.ObterPrazosDasDecisoesAsync(
            [.. emCurso.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)], cancellationToken);

    // Sem versão vigente nenhuma banca é apta. A versão que existe e não se deixa ler é defeito: a mensagem repete e fica na fila de erro.
    internal async Task<ConfiguracaoPublicada?> LerVigenteAsync(Guid processoSeletivoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await vigentes.LerAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (lida.IsSuccess) { return lida.Value?.Configuracao; }

        return ConfiguracaoVigenteDoProcesso.EhAusencia(lida.Error!)
            ? null
            : throw new InvalidOperationException($"A configuração vigente do processo {processoSeletivoId} não pôde ser lida ({lida.Error?.Code}).");
    }

    internal static IReadOnlyList<Guid> BancasPossiveis(JulgamentoDeRecurso julgamento, ConfiguracaoPublicada? vigente) =>
        vigente is null ? [] : EscolhaDaBancaDoRecurso.BancasPossiveis(
            vigente.Cronograma, vigente.Avaliacao, vigente.Vagas.ModalidadesOferecidas, julgamento.Contestada);

    // Fora de chamada, a versão que rege os motivos e a deliberação é a do último prazo em que se recorreu, e não a que indicou a
    // banca. O identificador da versão desempata períodos abertos no mesmo instante.
    internal static Guid VersaoDoUltimoPrazo(JulgamentoDeRecurso julgamento, IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes) =>
        julgamento.Recursos.Select(recurso => prazoDasDecisoes[recurso.DecisaoRecorridaId])
            .OrderBy(static prazo => prazo.InicioDaAdmissao).ThenBy(static prazo => prazo.VersaoConfiguracaoId)
            .Last().VersaoConfiguracaoId;
}

namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, para as inscrições que participam da classificação, as notas vigentes do ENEM e o que o retorno do INEP diz de cada uma, e devolve
/// as pessoas prontas para o cálculo ou as pendências (ADR-0149, ADR-0196). Não grava.
/// </summary>
/// <remarks>
/// Não autoriza e não trava: quem chama já decidiu a permissão, conferiu que as inscrições encerraram e lê sob a trava do processo, que a
/// importação das notas também pede, e a do cálculo da classificação, ou no mesmo instante do banco. Cada leitura é uma só para o
/// processo inteiro.
/// </remarks>
public sealed class LeituraDasNotasDaClassificacao(
    ILeitorDaEvidenciaDoRetornoDoInep retornos, AvaliacoesVigentesDaEtapa avaliacoes)
{
    /// <param name="inscricoes">Todas as que participam: o resultado só traz estas.</param>
    /// <exception cref="InvalidOperationException">
    /// A versão vigente não declara etapa do ENEM, ou a resposta do INEP não permite a conferência, como com as inscrições ainda abertas.
    /// </exception>
    internal async Task<ResultadoDaConferenciaDasNotas> LerAsync(
        Guid processoSeletivoId, ConfiguracaoPublicada configuracao, JanelaDaInscricao periodo, DateTimeOffset instante,
        IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes, CancellationToken cancellationToken)
    {
        Guid etapa = RegrasDoCalculoDaClassificacao.EtapaDoEnem(configuracao.Avaliacao)?.Id
            ?? throw new InvalidOperationException("A versão vigente não declara a etapa que usa a nota do ENEM.");
        string[] edicoes = [.. inscricoes.SelectMany(static inscricao => inscricao.Edicoes).Select(static edicao => edicao.Codigo).Distinct(StringComparer.Ordinal)];
        // Sem a lista de inscrições: o leitor devolve todas as enviadas do processo, sem receber milhares de identificadores.
        IReadOnlyList<EvidenciasDaInscricaoDoInep> lidas = await retornos.LerAsync(
            new(processoSeletivoId, etapa, periodo, instante, edicoes), cancellationToken).ConfigureAwait(false);
        AvaliacoesVigentesLidas notas = await avaliacoes.ListarAsync(
            configuracao, processoSeletivoId, etapa, [.. inscricoes.Select(static inscricao => inscricao.InscricaoId)], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> confirmadas = ConfirmacaoDoConflitoPendente.Confirmar(lidas, configuracao, etapa, notas.ConflitosPorAno);
        PendenciaNoCurso[] semAvaliacao = [.. notas.CursosSemLinhaConcorrente.ExceptBy(
            notas.Avaliacoes.Select(static nota => (nota.InscricaoId, nota.OfertaCursoId, nota.Edicao)), static curso => (curso.InscricaoId, curso.OfertaCursoOrigemId, curso.Edicao))];
        return ConferenciaDasNotasDoEnem.Conferir(inscricoes, new(notas.Avaliacoes, confirmadas, semAvaliacao, notas.CursosAguardandoDecisao), EditalParaApuracaoDaNota.De(configuracao));
    }
}

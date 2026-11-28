namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Results;

using Services;
using Services.Retificacao;

/// <summary>
/// O que a retificação confere sobre o que o processo já fez e o documento mudou: as diferenças que o corte não aceita
/// (apontadas no documento enviado) e as recusas das regras de prazo e do ciclo recursal aberto (no caminho canônico da
/// configuração, que quem monta a resposta converte em ponteiro do documento enviado).
/// </summary>
internal sealed record CondicoesConferidas(IReadOnlyList<FieldError> Alteracoes, IReadOnlyList<FieldError> Prazos)
{
    /// <summary>Nada a conferir: a operação não é uma retificação.</summary>
    public static CondicoesConferidas Nenhuma { get; } = new([], []);
}

/// <summary>
/// As condições da retificação conferidas no instante único da operação, depois da trava do processo: o corte (só prazo) e as
/// regras de prazo e o ciclo recursal aberto, sobre o cronograma que o processo passou a ter com o documento aplicado e o que a
/// versão base e a execução já fizeram. Todas as causas se acumulam, sobre os fatos que <see cref="LeituraDosFatosDaExecucao"/>
/// leu uma só vez, inclusive os itens já publicados que o ciclo recursal compara.
/// </summary>
public sealed class ConferenciaDasCondicoesDaRetificacao(LeituraDosFatosDaExecucao fatos)
{
    internal async Task<CondicoesConferidas> ConferirAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada daBase = origem.Base.VersaoReidratada.Value!.Configuracao;
        FatosDaExecucao lidos = await fatos.LerAsync(processo.Id, daBase, instante.Instante, cancellationToken).ConfigureAwait(false);
        AndamentoDasFases andamento = new(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, lidos);

        IReadOnlyList<FieldError> prazos = ConferenciaDosPrazosDaRetificacao.Conferir(processo.CronogramaFases, processo.Etapas, andamento);
        IReadOnlyList<FieldError> ciclos = ConferenciaDoCicloRecursalAberto.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas, lidos.ItensPublicados);

        return new CondicoesConferidas(AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes), [.. prazos, .. ciclos]);
    }
}

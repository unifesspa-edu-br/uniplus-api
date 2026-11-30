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
/// configuração, que quem monta a resposta converte em ponteiro do documento enviado) e as do ciclo novo (sem campo ou no item
/// do pedido, que não são caminho do documento e por isso não se convertem).
/// </summary>
internal sealed record CondicoesConferidas(IReadOnlyList<FieldError> Alteracoes, IReadOnlyList<FieldError> Prazos, IReadOnlyList<FieldError> CiclosNovos)
{
    /// <summary>Nada a conferir: a operação não é uma retificação.</summary>
    public static CondicoesConferidas Nenhuma { get; } = new([], [], []);
}

/// <summary>
/// As condições da retificação conferidas no instante único da operação, depois da trava do processo: o corte (só prazo) e as
/// regras de prazo, o ciclo recursal aberto e o ciclo novo declarado, sobre o cronograma que o processo passou a ter com o documento aplicado e o que a
/// versão base e a execução já fizeram. Todas as causas se acumulam, sobre os dados que <see cref="LeituraDosDadosDaExecucao"/>
/// leu uma só vez, inclusive os itens já publicados que o ciclo recursal e o ciclo novo comparam. A ordem das recusas é a dos prazos, da fase ou
/// etapa iniciada que sai, do ciclo recursal aberto e, por último, do ciclo novo.
/// </summary>
public sealed class ConferenciaDasCondicoesDaRetificacao(LeituraDosDadosDaExecucao dados)
{
    internal async Task<CondicoesConferidas> ConferirAsync(
        ProcessoSeletivo processo, RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada daBase = origem.Base.VersaoReidratada.Value!.Configuracao;
        DadosDaExecucao lidos = await dados.LerAsync(processo.Id, daBase, instante.Instante, cancellationToken).ConfigureAwait(false);
        AndamentoDasFases andamento = new(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, lidos);

        IReadOnlyList<FieldError> prazos = ConferenciaDosPrazosDaRetificacao.Conferir(processo.CronogramaFases, processo.Etapas, andamento);
        IReadOnlyList<FieldError> ciclos = ConferenciaDoCicloRecursalAberto.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas, lidos.ItensPublicados);

        IReadOnlyList<FieldError> ciclosNovos = ConferenciaDoCicloNovoDaRetificacao.Conferir(
            daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas, processo.CronogramaFases, processo.Etapas,
            origem.CiclosNovos, lidos, NomesDaVersaoPublicada(origem));

        return new CondicoesConferidas(AlteracoesAceitasNaRetificacao.Conferir(origem.Documento.Alteracoes), [.. prazos, .. ciclos], ciclosNovos);
    }

    // Os nomes vêm das cópias que a versão publicada guarda dos tipos de ato, e não do catálogo vivo; a leitura delas já foi conferida antes.
    private static NomesDosTiposDeAto NomesDaVersaoPublicada(RetificacaoPeloDocumento origem) =>
        new(origem.TiposJaCongelados().Value!.ToDictionary(static tipo => tipo.Key, static tipo => tipo.Value.Nome, StringComparer.Ordinal));
}

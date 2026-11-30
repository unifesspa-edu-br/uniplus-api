namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Queries.ProdutosPrevistos;

/// <summary>
/// O que a execução do processo já fez e que a retificação compara com o documento novo, lido uma só vez, depois do bloqueio
/// do processo e no instante único da operação: as fases e etapas já iniciadas e os itens do edital já publicados. A fonte que
/// não responde não vira "nada aconteceu": a falha propaga e nenhum dado se inventa.
/// </summary>
public sealed class LeituraDosDadosDaExecucao(IFasesIniciadasDoProcesso fasesIniciadas, IAtoDoProcessoRepository atos)
{
    internal async Task<DadosDaExecucao> LerAsync(
        Guid processoId, ConfiguracaoPublicada configuracaoDaBase, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        FasesIniciadas iniciadas = await fasesIniciadas.ObterAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AtoDoProcesso> atosDoProcesso = await atos.ListarDoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);

        return new DadosDaExecucao
        {
            Instante = instante,
            FasesIniciadas = iniciadas,
            ItensPublicados = ItensPublicados(atosDoProcesso, configuracaoDaBase),
        };
    }

    // A publicação do item vem do registro local dos atos, que enxerga também o ato ainda pendente de confirmação, e chega
    // ao domínio como o conjunto das identidades cuja primeira publicação existe.
    private static HashSet<IdentidadeDoItemDoEdital> ItensPublicados(IReadOnlyList<AtoDoProcesso> atosDoProcesso, ConfiguracaoPublicada daBase)
    {
        CadeiasDosProdutosPrevistos cadeias = CadeiasDosProdutosPrevistos.De(atosDoProcesso);

        return
        [
            .. IdentidadeDoItemDoEdital.Dos(daBase.Cronograma.CronogramaFases, daBase.Avaliacao.Etapas).Values
                .Where(item => cadeias.PrimeiraPublicacaoDe(item) is not null),
        ];
    }
}

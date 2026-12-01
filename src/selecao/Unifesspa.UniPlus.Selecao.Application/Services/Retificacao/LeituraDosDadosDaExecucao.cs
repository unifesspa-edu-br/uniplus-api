namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Results;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// O que a execução do processo já fez e que a retificação compara com o documento novo, lido uma só vez, depois do bloqueio
/// do processo e no instante único da operação: as fases e etapas já iniciadas e os itens do edital já publicados. A fonte que
/// não responde não vira "nada aconteceu": a falha propaga e nenhum dado se inventa.
/// </summary>
public sealed class LeituraDosDadosDaExecucao(IFasesIniciadasDoProcesso fasesIniciadas, IAtoDoProcessoRepository atos,
    ICertameDivulgadoRepository certames, PrazosAEncerrarDoProcesso prazos, IResolvedorFusoInstitucional fusos)
{
    internal async Task<DadosDaExecucao> LerAsync(
        Guid processoId, ConfiguracaoPublicada configuracaoDaBase, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        FasesIniciadas iniciadas = await fasesIniciadas.ObterAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AtoDoProcesso> atosDoProcesso = await atos.ListarDoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<CodigoDoFormulario, DateTimeOffset> pendentes = await PrazosPendentesAsync(processoId, instante, cancellationToken).ConfigureAwait(false);

        return new DadosDaExecucao
        {
            Instante = instante,
            FusoInstitucional = FusoInstitucional(),
            PrazosVencidosAEncerrar = pendentes,
            FasesIniciadas = iniciadas,
            ItensPublicados = ItensPublicados(atosDoProcesso, configuracaoDaBase),
        };
    }

    private TimeZoneInfo FusoInstitucional()
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
            throw new InvalidOperationException($"Não foi possível resolver o fuso institucional: {fuso.Error}");
        return fuso.Value!;
    }

    private async Task<IReadOnlyDictionary<CodigoDoFormulario, DateTimeOffset>> PrazosPendentesAsync(
        Guid processoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (await certames.ObterParaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false) is null)
            return new Dictionary<CodigoDoFormulario, DateTimeOffset>();
        IReadOnlyList<(CodigoDoFormulario CodigoDoFormulario, DateTimeOffset Fim, IReadOnlyList<Guid> Preenchimentos)> pendentes = await prazos.ListarAsync(processoId, instante, 1, cancellationToken).ConfigureAwait(false);
        return pendentes.ToDictionary(static prazo => prazo.CodigoDoFormulario, static prazo => prazo.Fim);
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

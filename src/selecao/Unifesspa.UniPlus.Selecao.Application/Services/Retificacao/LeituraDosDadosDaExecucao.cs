namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Results;

using Queries.ProdutosPrevistos;

using Services.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// O que a execução do processo já fez e que a retificação compara com o documento novo, lido uma só vez no instante
/// único da operação: as fases e etapas já iniciadas e os itens do edital já publicados. A fonte que não responde não
/// vira "nada aconteceu": a falha propaga e nenhum dado se inventa.
/// </summary>
public sealed class LeituraDosDadosDaExecucao(IFasesIniciadasDoProcesso fasesIniciadas, IAtoDoProcessoRepository atos,
    ICertameDivulgadoRepository certames, PrazosAEncerrarDoProcesso prazos, IResolvedorFusoInstitucional fusos,
    IConsultaDaComposicaoDasBancas composicaoDasBancas, IAtosPraticadosPelasBancas atosDasBancas)
{
    internal async Task<DadosDaExecucao> LerAsync(
        Guid processoId, ConfiguracaoPublicada configuracaoDaBase, DateTimeOffset instante, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        FasesIniciadas iniciadas = await fasesIniciadas.ObterAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AtoDoProcesso> atosDoProcesso = await atos.ListarDoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        (IReadOnlySet<Guid> Registradas, IReadOnlySet<Guid> EmMontagem, AtosDasBancas Atos) vinculos = await LerVinculosDasBancasAsync(processoId, bancas, instante, cancellationToken).ConfigureAwait(false);
        return new DadosDaExecucao
        {
            AtosDasBancas = vinculos.Atos,
            BancasComDesignacaoRegistrada = vinculos.Registradas,
            BancasComDesignacaoEmMontagem = vinculos.EmMontagem,
            Instante = instante,
            FusoInstitucional = FusoInstitucional(),
            PrazosVencidosAEncerrar = await PrazosPendentesAsync(processoId, instante, cancellationToken).ConfigureAwait(false),
            FasesIniciadas = iniciadas,
            ItensPublicados = CadeiasDosProdutosPrevistos.De(atosDoProcesso).ItensPublicados(configuracaoDaBase),
        };
    }

    private async Task<(IReadOnlySet<Guid> Registradas, IReadOnlySet<Guid> EmMontagem, AtosDasBancas Atos)> LerVinculosDasBancasAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        (IReadOnlySet<Guid> Registradas, IReadOnlySet<Guid> EmMontagem) designacoes = await LerDesignacoesAsync(bancas, instante, cancellationToken).ConfigureAwait(false);
        AtosDasBancas atos = await LerAtosAsync(processoId, bancas, cancellationToken).ConfigureAwait(false);
        return (designacoes.Registradas, designacoes.EmMontagem, atos);
    }

    internal async Task<AtosDasBancas> LerAtosAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        await atosDasBancas.LerAsync(processoId, bancas, cancellationToken).ConfigureAwait(false);

    internal async Task<(IReadOnlySet<Guid> Registradas, IReadOnlySet<Guid> EmMontagem)> LerDesignacoesAsync(
        IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca> composicoes = await ResumirBancasAsync(bancas, instante, cancellationToken).ConfigureAwait(false);
        return (composicoes.Where(static banca => banca.Value.TemDesignacaoRegistradaVigenteOuFutura).Select(static banca => banca.Key).ToHashSet(),
            composicoes.Where(static banca => banca.Value.TemRascunho).Select(static banca => banca.Key).ToHashSet());
    }

    private async Task<IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca>> ResumirBancasAsync(
        IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken) =>
        bancas.Count == 0 ? new Dictionary<Guid, ResumoDaComposicaoDaBanca>() :
        await composicaoDasBancas.ResumirAsync(bancas, instante, cancellationToken).ConfigureAwait(false);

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

}

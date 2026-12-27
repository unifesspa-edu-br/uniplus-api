namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais bancas da configuração podem receber o recurso contra uma decisão, pelo que o edital declara e, na decisão tomada em
/// uma chamada, pela modalidade em que a pessoa foi convocada (UNI-REQ-0274). A decisão é achada pela fase ou etapa que a tomou,
/// pelo tipo e pelo alvo; quem a julga é <see cref="QuemJulgaORecurso"/> que diz.
/// </summary>
internal static class EscolhaDaBancaDoRecurso
{
    /// <summary>
    /// Os identificadores das bancas possíveis para o recurso contra uma decisão tomada fora de chamada. O recurso só vai sozinho
    /// à banca quando há exatamente uma: com nenhuma, ou com mais de uma, ele aguarda. A configuração informada é a que vigora no
    /// processo.
    /// </summary>
    /// <param name="modalidadesOferecidas">As modalidades que o processo oferta, para saber se o filtro de uma banca exclui alguma.</param>
    /// <exception cref="ArgumentException">A decisão foi tomada em uma chamada, que segue a versão da chamada.</exception>
    internal static IReadOnlyList<Guid> BancasPossiveis(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, IReadOnlyList<string> modalidadesOferecidas,
        DecisaoContestada contestada)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);
        ArgumentNullException.ThrowIfNull(contestada);
        if (contestada.ChamadaId is not null)
        {
            throw new ArgumentException("A banca da decisão tomada em uma chamada depende da pessoa convocada.", nameof(contestada));
        }

        return [.. PossiveisSemConhecerAPessoa(
                ItensDaDecisao(cronograma, avaliacao, contestada), Conferencias(cronograma, avaliacao), modalidadesOferecidas)
            .Select(static banca => banca.Id)];
    }

    /// <summary>
    /// As bancas que julgam o recurso contra a decisão e atendem a modalidade em que a pessoa foi convocada. A que impede quem
    /// avaliou de julgar e a que só atende algumas categorias de candidato continuam na lista, porque só dá para afastá-las
    /// sabendo quem avaliou a pessoa e o que ela comprova.
    /// </summary>
    internal static IReadOnlyList<BancaDeclarada> QueAtendemAPessoa(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, string modalidadeDeOrigem, DecisaoContestada contestada)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentException.ThrowIfNullOrWhiteSpace(modalidadeDeOrigem);
        ArgumentNullException.ThrowIfNull(contestada);

        return QueAtendemAPessoa(cronograma, avaliacao, modalidadeDeOrigem, BancasDaAnalise(cronograma, avaliacao, contestada).Julgadoras);
    }

    internal static IReadOnlyList<BancaDeclarada> QueAtendemAPessoa(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, string modalidadeDeOrigem, IReadOnlySet<BancaDeclarada> declaradas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modalidadeDeOrigem);
        ConferenciasDasBancasPorChave conferencias = Conferencias(cronograma, avaliacao);
        return [.. declaradas.Where(banca => Atende(banca, conferencias, [modalidadeDeOrigem]))
            .OrderBy(static banca => banca.Tipo.Codigo.Codigo(), StringComparer.Ordinal).ThenBy(static banca => banca.PosicaoNoTipo)];
    }

    /// <summary>As bancas que avaliaram o item da decisão contestada, julguem ou não o recurso dela.</summary>
    internal static IReadOnlySet<Guid> AvaliadorasDaDecisao(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, DecisaoContestada contestada) =>
        DeclaracoesDasAvaliadoras(cronograma, avaliacao, contestada).Select(static banca => banca.Id).ToHashSet();

    internal static IReadOnlySet<BancaDeclarada> DeclaracoesDasAvaliadoras(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, DecisaoContestada contestada)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(contestada);

        return ItensDaDecisao(cronograma, avaliacao, contestada)
            .SelectMany(static item => item.Avaliadoras)
            .ToHashSet();
    }

    internal static (IReadOnlySet<BancaDeclarada> Julgadoras, IReadOnlySet<Guid> Declaradas) BancasDaAnalise(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, DecisaoContestada contestada)
    {
        QuemJulgaORecurso.ItemJulgado[] itens = ItensDaDecisao(cronograma, avaliacao, contestada);
        IReadOnlySet<BancaDeclarada> julgadoras = QuemJulgaORecurso.BancasQueJulgam(itens);
        HashSet<Guid> declaradas = julgadoras.Select(static banca => banca.Id).ToHashSet();
        declaradas.UnionWith(itens.SelectMany(static item => item.Avaliadoras).Select(static banca => banca.Id));
        return (julgadoras, declaradas);
    }

    private static QuemJulgaORecurso.ItemJulgado[] ItensDaDecisao(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, DecisaoContestada contestada) =>
    [
        .. QuemJulgaORecurso.Itens(CronogramaDoProcesso.Do(cronograma.CronogramaFases), EtapasDoProcesso.Das(avaliacao.Etapas))
            .Where(item => EhDaDecisao(item, contestada)),
    ];

    private static ConferenciasDasBancasPorChave Conferencias(CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao) =>
        cronograma.ConferenciasDasBancas.Com(avaliacao.ConferenciasDasBancas);

    // Com mais de uma banca, qual delas julga depende da pessoa: de quem a avaliou, da modalidade dela e da divisão entre as
    // bancas. Retirar uma pelo que ela declara poderia deixar só a que não serve à pessoa, e por isso todas continuam possíveis.
    private static IEnumerable<BancaDeclarada> PossiveisSemConhecerAPessoa(
        QuemJulgaORecurso.ItemJulgado[] itens, ConferenciasDasBancasPorChave conferencias, IReadOnlyList<string> modalidadesOferecidas)
    {
        IReadOnlySet<BancaDeclarada> julgam = QuemJulgaORecurso.BancasQueJulgam(itens);
        return julgam.Count > 1
            ? julgam
            : julgam.Where(banca => !DependeDaPessoa(banca, conferencias, modalidadesOferecidas));
    }

    /// <summary>
    /// Se só dá para saber que a banca pode julgar olhando a pessoa: quem a avaliou, o que ela comprova ou a modalidade dela. A
    /// banca que atende todas as modalidades ofertadas não exclui ninguém pela modalidade.
    /// </summary>
    private static bool DependeDaPessoa(
        BancaDeclarada banca, ConferenciasDasBancasPorChave conferencias, IReadOnlyList<string> modalidadesOferecidas) =>
        banca.ImpedeQuemAvaliouDeJulgarORecurso is true
        || banca.CandidatosAtendidos.Count > 0
        || !Atende(banca, conferencias, modalidadesOferecidas);

    private static bool Atende(BancaDeclarada banca, ConferenciasDasBancasPorChave conferencias, IReadOnlyList<string> modalidades) =>
        conferencias.Buscar(banca.Chave) is not { } conferencia || conferencia.Filtro.NaoExclui(modalidades);

    private static bool EhDaDecisao(QuemJulgaORecurso.ItemJulgado item, DecisaoContestada contestada) =>
        item.Procedimento is { } procedimento
        && procedimento.TipoDeDecisao == contestada.TipoDeDecisao
        && procedimento.Alvo == contestada.Alvo
        && FoiTomadaEm(contestada.Lugar, item);

    // A etapa pode ter decidido o item de um recurso que a fase abre, e continua sendo dela a decisão.
    private static bool FoiTomadaEm(LugarDaDecisao lugar, QuemJulgaORecurso.ItemJulgado item) =>
        item.Decisao.EtapaQueDecidiu is { } etapa
            ? etapa.Etapa.Id == lugar.EtapaProcessoId
            : item.Recurso is RecursoNaFase daFase && daFase.Fase.OrigemId == lugar.TipoFaseOrigemId;
}

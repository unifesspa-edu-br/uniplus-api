namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais bancas da configuração podem receber o recurso contra uma decisão, só pelo que o edital declara (UNI-REQ-0274). A
/// decisão é achada pela fase ou etapa que a tomou, pelo tipo e pelo alvo; quem a julga é <see cref="QuemJulgaORecurso"/> que diz.
/// </summary>
internal static class EscolhaDaBancaDoRecurso
{
    /// <summary>
    /// Os identificadores das bancas possíveis. O recurso só vai sozinho à banca quando há exatamente uma: com nenhuma, ou com
    /// mais de uma, ele aguarda. A configuração informada é a que vigora no processo, e por isso a decisão tomada em uma chamada,
    /// que segue a versão da chamada, não tem banca possível aqui.
    /// </summary>
    /// <param name="modalidadesOferecidas">As modalidades que o processo oferta, para saber se o filtro de uma banca exclui alguma.</param>
    internal static IReadOnlyList<Guid> BancasPossiveis(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, IReadOnlyList<string> modalidadesOferecidas,
        DecisaoContestada contestada)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);
        ArgumentNullException.ThrowIfNull(contestada);
        if (contestada.ChamadaId is not null) { return []; }

        QuemJulgaORecurso.ItemJulgado[] itens =
        [
            .. QuemJulgaORecurso.Itens(CronogramaDoProcesso.Do(cronograma.CronogramaFases), EtapasDoProcesso.Das(avaliacao.Etapas))
                .Where(item => EhDaDecisao(item, contestada)),
        ];
        ConferenciasDasBancasPorChave conferencias = cronograma.ConferenciasDasBancas.Com(avaliacao.ConferenciasDasBancas);
        return [.. PossiveisSemConhecerAPessoa(itens, conferencias, modalidadesOferecidas).Select(static banca => banca.Id)];
    }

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
        || (conferencias.Buscar(banca.Chave) is { } conferencia && !conferencia.Filtro.NaoExclui(modalidadesOferecidas));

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

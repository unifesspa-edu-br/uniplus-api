namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas exigidas para homologar inscrições e importar candidatos de fora. A banca de importação das notas do INEP
/// é conferida em <see cref="BancaDaConsultaDoInep"/>. A banca de homologação
/// avalia o mérito e julga a homologação das inscrições (<see cref="TipoDeBancaCopiado.AvaliaODecisao"/>); a de importação
/// é reconhecida pelo papel. A parte recusada na leitura pode deixar a exigência sem julgar e o item pendente.
/// </summary>
public static class ExigenciaDasBancasDaHomologacao
{
    private static readonly DomainError ImportacaoExternaSemBanca = new(
        ProcessoSeletivoErrorCodes.ImportacaoExternaSemBancaDeImportacaoDeCandidatos,
        "O processo importa candidatos de fora e não prevê a banca de importação de candidatos em nenhuma fase ou etapa. Acrescente essa banca onde os candidatos são importados.");

    private sealed record FaseNaPosicao(FaseDeclarada Fase, int Posicao);

    /// <summary>
    /// Cada fase que homologa tem a banca de homologação das inscrições, nela ou nas etapas dela. Sem fase que homologa,
    /// a inscrição própria atende à exigência; a importação externa e a origem por declarar ficam sem julgamento.
    /// </summary>
    internal static Veredicto BancaDeHomologacaoDasInscricoes(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        if (origem is null)
        {
            return Veredicto.SemJulgar;
        }

        FaseNaPosicao[] homologam = [.. cronograma.Fases.Select(static (fase, posicao) => new FaseNaPosicao(fase, posicao)).Where(static par => ExigenciaDaHomologacaoPorOrigem.HomologaAsInscricoes(par.Fase))];
        FaseOuEtapaCitada[] fasesRecusadas = ExigenciaDaHomologacaoPorOrigem.FasesRecusadasQueImpedemConhecerHomologacao(cronograma);
        return JulgarHomologacaoPorFasesEOrigem(origem.Value, homologam, fasesRecusadas, etapas);
    }

    private static Veredicto JulgarHomologacaoPorFasesEOrigem(OrigemCandidatos origem, FaseNaPosicao[] homologam, FaseOuEtapaCitada[] fasesRecusadas, EtapasDoProcesso etapas)
    {
        if (fasesRecusadas.Length == 0 && homologam.Length == 0 && origem != OrigemCandidatos.ImportacaoExterna)
        {
            return Veredicto.Atendido;
        }

        return fasesRecusadas.Length > 0 || homologam.Length == 0
            ? new([], fasesRecusadas, homologam.Length == 0 && fasesRecusadas.Length == 0)
            : JulgarBancasDasFases(homologam, etapas);
    }

    private static Veredicto JulgarBancasDasFases(FaseNaPosicao[] homologam, EtapasDoProcesso etapas)
    {
        (FaseNaPosicao Par, FaseOuEtapaCitada[] Recusadas)[] semBanca = homologam.Where(par => !TemBancaDeHomologacao(par.Fase, etapas))
            .Select(par => (Par: par, Recusadas: BancasDaFaseRecusadas(par.Fase, etapas))).ToArray();
        return Veredicto.Com(
            [.. semBanca.Where(static par => par.Recusadas.Length == 0).Select(static par => CausaDaFase(par.Par))],
            [.. semBanca.SelectMany(static par => par.Recusadas)]);
    }

    /// <summary>O processo que importa candidatos de fora tem a banca de importação de candidatos em alguma fase ou etapa.</summary>
    internal static Veredicto BancaDeImportacaoDeCandidatos(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) => origem switch
    {
        null => Veredicto.SemJulgar,
        OrigemCandidatos.ImportacaoExterna => ComBancaDeImportacaoDeCandidatos(cronograma, etapas),
        _ => Veredicto.Atendido,
    };

    // Quem decide é o papel copiado. Sem a banca entre as declaradas, parte recusada na leitura pode escondê-la, e a recusa
    // não se afirma.
    private static Veredicto ComBancaDeImportacaoDeCandidatos(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        if (BancasDoProcesso(cronograma, etapas).Any(banca => banca.Tipo.Papel == PapelDaBanca.ImportaCandidatos))
        {
            return Veredicto.Atendido;
        }

        IReadOnlyList<FaseOuEtapaCitada> recusadas = ConferenciaDasBancas.FasesEEtapasComBancasRecusadas(cronograma, etapas);
        return recusadas.Count > 0 ? Veredicto.SemJulgarPor(recusadas)
            : Veredicto.Recusado([new FieldError(CronogramaDoProcesso.ListaDasFases, ImportacaoExternaSemBanca)]);
    }

    private static bool TemBancaDeHomologacao(FaseDeclarada fase, EtapasDoProcesso etapas) =>
        BancasDeHomologacaoDasInscricoes(fase, etapas).Any();

    /// <summary>As bancas da fase e de suas etapas que avaliam a homologação das inscrições.</summary>
    public static IEnumerable<BancaDeclarada> BancasDeHomologacaoDasInscricoes(FaseDeclarada fase, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(etapas);
        return fase.Bancas.Declaradas.Concat(etapas.DaFase(fase).SelectMany(static etapa => etapa.Bancas.Declaradas))
            .Where(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.HomologacaoDasInscricoes));
    }

    private static BancaDeclarada[] BancasDoProcesso(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        [.. cronograma.Fases.SelectMany(static fase => fase.Bancas.Declaradas), .. etapas.Etapas.SelectMany(static etapa => etapa.Bancas.Declaradas)];

    internal static FaseOuEtapaCitada[] BancasDaFaseRecusadas(FaseDeclarada fase, EtapasDoProcesso etapas) =>
    [
        .. fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas) ? new[] { fase.Citada } : [],
        .. etapas.EtapasRecusadasPelaLeitura,
        .. new EtapasDoProcesso([.. etapas.DaFase(fase)]).EtapasComParteRecusadaEm(EtapaDeclarada.ListaDasBancas),
    ];

    private static FieldError CausaDaFase(FaseNaPosicao par) => CronogramaDoProcesso.NaFase(
        par.Posicao,
        FaseDeclarada.ListaDasBancasRequeridas,
        new DomainError(
            ProcessoSeletivoErrorCodes.HomologacaoDasInscricoesSemBanca,
            $"A fase {par.Fase.Citacao} homologa as inscrições, e nem ela nem as etapas dela preveem banca que julgue a homologação das inscrições. Toda origem de candidatos exige essa banca. Acrescente-a à fase ou a uma etapa dela."));
}

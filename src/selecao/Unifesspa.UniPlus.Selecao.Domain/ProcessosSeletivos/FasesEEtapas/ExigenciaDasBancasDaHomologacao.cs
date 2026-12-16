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
/// As bancas exigidas para homologar inscrições em cada fase e para importar candidatos de fora. A banca de homologação
/// avalia o mérito e julga a homologação das inscrições (<see cref="TipoDeBancaCopiado.AvaliaODecisao"/>); a de importação
/// é reconhecida pelo papel. A parte recusada na leitura pode deixar a exigência sem julgar e o item pendente.
/// </summary>
internal static class ExigenciaDasBancasDaHomologacao
{
    private static readonly DomainError ImportacaoExternaSemBanca = new(
        ProcessoSeletivoErrorCodes.ImportacaoExternaSemBancaDeImportacaoDeCandidatos,
        "O processo importa candidatos de fora e não prevê a banca de importação de candidatos em nenhuma fase ou etapa. Acrescente essa banca onde os candidatos são importados.");

    private sealed record FaseNaPosicao(FaseDeclarada Fase, int Posicao);

    /// <summary>As causas das exigências, na ordem: homologação e importação de candidatos.</summary>
    internal static IReadOnlyList<FieldError> Causas(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
    [
        .. BancaDeHomologacaoDasInscricoes(origem, cronograma, etapas).Causas,
        .. BancaDeImportacaoDeCandidatos(origem, cronograma, etapas).Causas,
    ];

    /// <summary>
    /// Cada fase que homologa tem a banca de homologação das inscrições, nela ou nas etapas dela. Sem fase que homologa, ou com
    /// a origem por declarar, a exigência não se julga.
    /// </summary>
    internal static Veredicto BancaDeHomologacaoDasInscricoes(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        FaseNaPosicao[] homologam = [.. cronograma.Fases.Select(static (fase, posicao) => new FaseNaPosicao(fase, posicao)).Where(static par => ExigenciaDaHomologacaoPorOrigem.HomologaAsInscricoes(par.Fase))];

        if (origem is null || homologam.Length == 0 || FasesSemJulgar(cronograma))
        {
            return Veredicto.SemJulgar;
        }

        FaseNaPosicao[] semBanca = [.. homologam.Where(par => !TemBancaDeHomologacao(par.Fase, etapas))];

        return new(
            [.. semBanca.Where(par => !BancasDaFaseIncertas(par.Fase, etapas)).Select(CausaDaFase)],
            [], semBanca.Any(par => BancasDaFaseIncertas(par.Fase, etapas)));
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
    private static Veredicto ComBancaDeImportacaoDeCandidatos(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        BancasDoProcesso(cronograma, etapas).Any(banca => banca.Tipo.Papel == PapelDaBanca.ImportaCandidatos) ? Veredicto.Atendido
        : BancasDoProcessoIncertas(cronograma, etapas) ? Veredicto.SemJulgar
        : Veredicto.Recusado([new FieldError(CronogramaDoProcesso.ListaDasFases, ImportacaoExternaSemBanca)]);

    // A lista de fases ou a regra de homologação recusada na leitura: não se sabe quais fases homologam.
    private static bool FasesSemJulgar(CronogramaDoProcesso cronograma) =>
        cronograma.TemParteRecusadaNaListaDeFases || ExigenciaDaHomologacaoPorOrigem.RegraRecusadaEmAlgumaFase(cronograma);

    private static bool TemBancaDeHomologacao(FaseDeclarada fase, EtapasDoProcesso etapas) =>
        fase.Bancas.Declaradas.Concat(etapas.DaFase(fase).SelectMany(static etapa => etapa.Bancas.Declaradas))
            .Any(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.HomologacaoDasInscricoes));

    private static BancaDeclarada[] BancasDoProcesso(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        [.. cronograma.Fases.SelectMany(static fase => fase.Bancas.Declaradas), .. etapas.Etapas.SelectMany(static etapa => etapa.Bancas.Declaradas)];

    private static bool BancasDaFaseIncertas(FaseDeclarada fase, EtapasDoProcesso etapas) =>
        fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas)
        || etapas.LeituraRecusouEtapa
        || etapas.DaFase(fase).Any(static etapa => etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas));

    // A fase ou a etapa que a leitura recusou inteira pode ter a banca, e a lista de bancas recusada em parte também.
    private static bool BancasDoProcessoIncertas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        cronograma.TemParteRecusadaNaListaDeFases
        || etapas.LeituraRecusouEtapa
        || cronograma.Fases.Any(static fase => fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas))
        || etapas.Etapas.Any(static etapa => etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas));

    private static FieldError CausaDaFase(FaseNaPosicao par) => CronogramaDoProcesso.NaFase(
        par.Posicao,
        FaseDeclarada.ListaDasBancasRequeridas,
        new DomainError(
            ProcessoSeletivoErrorCodes.HomologacaoDasInscricoesSemBanca,
            $"A fase {par.Fase.Citacao} homologa as inscrições, e nem ela nem as etapas dela preveem banca que julgue a homologação das inscrições. Toda origem de candidatos exige essa banca. Acrescente-a à fase ou a uma etapa dela."));
}

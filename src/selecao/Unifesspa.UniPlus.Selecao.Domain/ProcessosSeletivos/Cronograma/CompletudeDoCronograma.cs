namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o cronograma precisa ter para ser publicado, além da estrutura: a janela da fase que ancora a inscrição, a unidade
/// responsável de cada fase, a data final da fase que não publica resultado definitivo e o período de isenção. Cada causa sai na
/// posição da fase a que se refere.
/// </summary>
internal static class CompletudeDoCronograma
{
    internal static IReadOnlyList<FieldError> Recusas(CronogramaDoProcesso cronograma, TimeZoneInfo? fuso) =>
    [
        .. JanelaDaInscricaoAusente(cronograma),
        .. UnidadesResponsaveisAusentes(cronograma),
        .. FasesSemDefinitivoSemDataFinal(cronograma),
        .. JanelaDeIsencao.Recusas(cronograma, fuso),
    ];

    internal static IReadOnlyList<ItemConformidade> Itens(CronogramaDoProcesso cronograma, TimeZoneInfo? fuso) =>
    [
        ItemDaJanelaDaInscricao(cronograma),
        ItemDaUnidadeResponsavel(cronograma),
        ItemDaDataFinalDaFaseSemDefinitivo(cronograma),
        ItemDaJanelaDeIsencao(cronograma, fuso),
    ];

    private static ItemConformidade ItemDaJanelaDaInscricao(CronogramaDoProcesso cronograma) =>
        Veredicto.Com([.. JanelaDaInscricaoAusente(cronograma)], cronograma.FasesRecusadasPelaLeitura).NoItem(
            "cronograma_fase_que_coleta_inscricao_sem_janela", DimensaoConformidade.Cronograma,
            "Cronograma: a fase que coleta inscrição tem início e fim definidos");

    private static ItemConformidade ItemDaUnidadeResponsavel(CronogramaDoProcesso cronograma)
    {
        FaseOuEtapaCitada[] partes = [.. cronograma.FasesComParteRecusadaEm(FaseDeclarada.CampoDaUnidadeResponsavel), .. cronograma.FasesRecusadasPelaLeitura];
        return Veredicto.Com([.. UnidadesResponsaveisAusentes(cronograma)], partes).NoItem(
            "cronograma_fase_sem_unidade_responsavel", DimensaoConformidade.Cronograma,
            "Cronograma: toda fase tem a unidade responsável definida");
    }

    private static ItemConformidade ItemDaDataFinalDaFaseSemDefinitivo(CronogramaDoProcesso cronograma)
    {
        FaseOuEtapaCitada[] partes = [.. cronograma.FasesComParteRecusadaEm(FaseDeclarada.ListaDosProdutos), .. cronograma.FasesRecusadasPelaLeitura];
        return Veredicto.Com([.. FasesSemDefinitivoSemDataFinal(cronograma)], partes).NoItem(
            "cronograma_fase_sem_definitivo_sem_data_final", DimensaoConformidade.Cronograma,
            "Cronograma: a fase que não publica resultado definitivo declara a data final do período");
    }

    private static ItemConformidade ItemDaJanelaDeIsencao(CronogramaDoProcesso cronograma, TimeZoneInfo? fuso)
    {
        IReadOnlyList<FaseOuEtapaCitada> partes = cronograma.FasesRecusadasPelaLeitura;
        return new ItemConformidade("cronograma_janela_de_isencao", DimensaoConformidade.Cronograma,
            FaseOuEtapaCitada.ComParteRecusada("Cronograma: o período de solicitação de isenção abre com a inscrição, fecha antes dela e dura cinco dias", partes),
            JanelaDeIsencao.Conforme(cronograma, fuso) && partes.Count == 0);
    }

    // A fase que coleta inscrição declara o prazo que o edital publica, então precisa de janela mesmo quando a data é definida
    // na execução. É a mesma fase que ancora o período, e não "alguma fase de coleta": fossem conjuntos diferentes, a projeção
    // poderia tirar o período de uma fase enquanto a recusa olhasse outra.
    private static IEnumerable<FieldError> JanelaDaInscricaoAusente(CronogramaDoProcesso cronograma) =>
        cronograma.FaseQueAncoraOPeriodoDeInscricao is { } ancora && ancora.Janela.ExtremoAusente is { } extremoAusente
            ? [CronogramaDoProcesso.NaFase(
                cronograma.PosicaoDe(ancora),
                extremoAusente,
                RecusasDaJanelaDaInscricao.FaseQueColetaInscricaoSemJanela(ancora.Citacao))]
            : [];

    private static IEnumerable<FieldError> UnidadesResponsaveisAusentes(CronogramaDoProcesso cronograma) =>
        cronograma.Fases
            .Select((fase, posicao) => (fase, posicao))
            .Where(static par => !par.fase.TemUnidadeResponsavel && !UnidadeRecusada(par.fase))
            .Select(par => CronogramaDoProcesso.NaFase(
                par.posicao,
                FaseDeclarada.CampoDaUnidadeResponsavel,
                new DomainError(
                    "ProcessoSeletivo.FaseSemUnidadeResponsavel",
                    $"A fase {par.fase.Citacao} não tem unidade responsável definida — toda fase publicada responde a uma unidade da Unifesspa.")));

    // A fase que não publica definitivo só conclui no fim do período: sem a data final, a fase seguinte não teria o dado que a libera.
    // A fase com data fixada no edital já recusa o período incompleto, e a lista de produtos recusada não diz o que a fase publica.
    private static IEnumerable<FieldError> FasesSemDefinitivoSemDataFinal(CronogramaDoProcesso cronograma) =>
        cronograma.Fases
            .Select((fase, posicao) => (fase, posicao))
            .Where(static par => SemDefinitivoSemDataFinal(par.fase))
            .Select(par => CronogramaDoProcesso.NaFase(
                par.posicao,
                "fim",
                new DomainError(
                    ProcessoSeletivoErrorCodes.FaseSemDefinitivoSemDataFinal,
                    $"A fase {par.fase.Citacao} não publica resultado definitivo e não declara a data final do período. Declare a data final no cronograma; ela pode ser mudada depois por retificação do edital.")));

    private static bool SemDefinitivoSemDataFinal(FaseDeclarada fase) =>
        !fase.DataFixadaNoEdital
        && !fase.ParteRecusadaEm(FaseDeclarada.ListaDosProdutos)
        && !fase.Atos.PublicaResultadoDefinitivo
        && fase.Janela.Fim is null;

    // A unidade que a leitura recusou não está ausente: a causa é a da leitura, e o item do painel fica pendente em vez de aprovado.
    private static bool UnidadeRecusada(FaseDeclarada fase) => fase.ParteRecusadaEm(FaseDeclarada.CampoDaUnidadeResponsavel);
}

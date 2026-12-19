namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que cada origem de candidatos exige da homologação das inscrições (UNI-REQ-0264, 0340 e 0342). A fase que homologa é a
/// que declara a regra de homologação: o tipo de decisão que ela declara é conferido na cobertura dos motivos, e o resultado
/// que a regra aponta, na declaração da fase. A confirmação do INEP só pode constar quando as etapas usam a nota do ENEM. Cada exigência julga só o que se pode saber: a parte que a leitura do documento recusou
/// deixa a regra sem julgar, e o item do painel fica pendente.
/// </summary>
internal static class ExigenciaDaHomologacaoPorOrigem
{
    private const string CampoDasFases = "fases";
    private const string CampoDaRegra = "regraDeHomologacao";

    /// <summary>
    /// As causas da exigência, na ordem em que o autor as corrige: a fase ausente, o ciclo da importação externa e a confirmação
    /// do INEP. A falta da fase de coleta é conferida antes, pelo cronograma.
    /// </summary>
    internal static IReadOnlyList<FieldError> Causas(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        return
        [
            .. FaseQueHomologa(origem, cronograma).Causas,
            .. CicloDaImportacaoExterna(origem, cronograma).Causas,
            .. ConfirmacaoDoInep(cronograma, etapas).Causas,
        ];
    }

    /// <summary>Os itens do painel, cada um derivado do veredicto da exigência de que a conferência tira as causas.</summary>
    internal static IReadOnlyList<ItemConformidade> Itens(OrigemCandidatos? origem, CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        return
        [
            FaseQueHomologa(origem, cronograma).NoItem("cronograma_homologacao_das_inscricoes_exigida", DimensaoConformidade.Cronograma, "Cronograma: a importação externa tem a fase que homologa as inscrições"),
            CicloDaImportacaoExterna(origem, cronograma).NoItem("cronograma_homologacao_das_inscricoes_com_ciclo_recursal", DimensaoConformidade.Cronograma, "Cronograma: a homologação da importação externa tem o resultado preliminar, o período de recurso e o definitivo"),
            ConfirmacaoDoInep(cronograma, etapas).NoItem("cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep", DimensaoConformidade.Cronograma, "Cronograma: a condição do INEP só consta na homologação das inscrições se o processo usa a nota do ENEM"),
        ];
    }

    // Sem a fase que tem a regra não há resultado nem condição a conferir, e a recusa é só desta. Com fase recusada pela leitura
    // não se sabe se a regra está nela.
    private static Veredicto FaseQueHomologa(OrigemCandidatos? origem, CronogramaDoProcesso cronograma)
    {
        if (origem is not null and not OrigemCandidatos.ImportacaoExterna || cronograma.Fases.Any(HomologaAsInscricoes))
        {
            return Veredicto.Atendido;
        }

        if (origem is null)
        {
            return Veredicto.SemJulgar;
        }

        FaseOuEtapaCitada[] recusadas = FasesRecusadasQueImpedemConhecerHomologacao(cronograma);
        return recusadas.Length > 0 ? Veredicto.SemJulgarPor(recusadas)
            : Veredicto.Recusado([new FieldError(CampoDasFases, FaseAusente())]);
    }

    internal static FaseOuEtapaCitada[] FasesRecusadasQueImpedemConhecerHomologacao(CronogramaDoProcesso cronograma) =>
    [
        .. cronograma.FasesRecusadasPelaLeitura,
        .. cronograma.FasesComParteRecusadaEm(FaseDeclarada.CampoDaRegraDeHomologacao),
    ];

    /// <summary>Se a fase homologa as inscrições: declara a regra de homologação, e a leitura não a recusou.</summary>
    internal static bool HomologaAsInscricoes(FaseDeclarada fase) =>
        !fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeHomologacao) && fase.Atos.RegraDeHomologacao is not null;

    private static DomainError FaseAusente() => new(
        ProcessoSeletivoErrorCodes.ImportacaoExternaSemHomologacaoDasInscricoes,
        "O processo importa candidatos de fora, e nenhuma fase do cronograma tem a regra de homologação das inscrições.");

    // Basta uma fase completa. A fase que pode estar completa sem que se saiba, por parte recusada na leitura, impede concluir
    // que nenhuma está.
    private static Veredicto CicloDaImportacaoExterna(OrigemCandidatos? origem, CronogramaDoProcesso cronograma)
    {
        if (origem != OrigemCandidatos.ImportacaoExterna)
        {
            return origem is null ? Veredicto.SemJulgar : Veredicto.Atendido;
        }

        CicloDaFase[] fases = [.. cronograma.Fases.Select(CicloDaFase.De).Where(static ciclo => HomologaAsInscricoes(ciclo.Fase))];

        FaseOuEtapaCitada[] recusadas = [.. FasesRecusadasQueImpedemConhecerHomologacao(cronograma),
            .. fases.Where(static ciclo => ciclo.Estado == EstadoDoCiclo.Indeterminado).Select(static ciclo => ciclo.Fase.Citada)];
        return fases.Any(static ciclo => ciclo.Estado == EstadoDoCiclo.Completo) ? Veredicto.Atendido
            : recusadas.Length > 0 ? Veredicto.SemJulgarPor(recusadas) : PrimeiraFaseIncompleta(fases);
    }

    // Sem nenhuma completa, a recusa é a da primeira na ordem do cronograma, para o veredicto não depender da ordem da coleção.
    private static Veredicto PrimeiraFaseIncompleta(CicloDaFase[] fases)
    {
        FieldError[] recusa =
        [
            .. fases
                .Where(static ciclo => ciclo.Estado == EstadoDoCiclo.Incompleto)
                .OrderBy(static ciclo => ciclo.Fase.Ordem)
                .Take(1)
                .Select(static ciclo => CronogramaDoProcesso.NaFase(ciclo.Posicao, CampoDaRegra, CicloIncompleto(ciclo.Fase))),
        ];

        return recusa.Length == 0 ? Veredicto.SemJulgar : Veredicto.Recusado(recusa);
    }

    private static DomainError CicloIncompleto(FaseDeclarada fase) => new(
        ProcessoSeletivoErrorCodes.ImportacaoExternaSemJanelaDeRecurso,
        $"A fase {fase.Citacao} homologa as inscrições e precisa publicar o resultado preliminar e o definitivo do resultado que a regra aponta, com o período de recurso iniciado pelo preliminar.");

    private static Veredicto ConfirmacaoDoInep(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        etapas.UsoDaNotaDoEnemIndeterminado ? Veredicto.SemJulgarPor(etapas.EtapasRecusadasPelaLeitura)
        : InepDasFases(cronograma, etapas.UsaNotaDoEnem);

    private static Veredicto InepDasFases(CronogramaDoProcesso cronograma, bool usaNotaDoEnem)
    {
        (FaseDeclarada Fase, int Posicao)[] fases =
            [.. cronograma.Fases.Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
                .Where(par => !usaNotaDoEnem && par.Fase.Atos.RegraDeHomologacao is { TemConfirmacaoDoInep: true })
                .Where(static par => !par.Fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeHomologacao))];

        return new(
            [.. fases.SelectMany(par => CausasDoInepSemNotaDoEnem(par.Fase, par.Posicao))],
            FasesRecusadasQueImpedemConhecerHomologacao(cronograma), false);
    }

    private static IEnumerable<FieldError> CausasDoInepSemNotaDoEnem(FaseDeclarada fase, int posicao) =>
        fase.Atos.RegraDeHomologacao!.CondicoesDoInep()
            .Select(par => RecusaDaConfirmacaoDoInepSemNotaDoEnem.Criar(posicao, fase.Citacao, par.Alternativa, par.Posicao));

    private enum EstadoDoCiclo
    {
        Completo,
        Incompleto,
        JaRecusada,
        Indeterminado,
    }

    // O resultado ausente ou que não é produto da fase já é recusa da declaração dela: aqui a fase não se julga, e não conta como completa.
    private readonly record struct CicloDaFase(FaseDeclarada Fase, int Posicao, EstadoDoCiclo Estado)
    {
        internal static CicloDaFase De(FaseDeclarada fase, int posicao) => new(fase, posicao, EstadoDe(fase));

        private static EstadoDoCiclo EstadoDe(FaseDeclarada fase)
        {
            if (fase.Atos.RegraDeHomologacao?.ResultadoAtoCodigo is not { } resultado)
            {
                return EstadoDoCiclo.JaRecusada;
            }

            return fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeRecurso) ? EstadoDoCiclo.Indeterminado
                : Completo(fase.Atos, resultado) ? EstadoDoCiclo.Completo
                : fase.ParteRecusadaEm(FaseDeclarada.ListaDosProdutos) ? EstadoDoCiclo.Indeterminado
                : fase.Atos.PublicaComPapel(resultado) ? EstadoDoCiclo.Incompleto
                : EstadoDoCiclo.JaRecusada;
        }

        private static bool Completo(AtosDaFase atos, string resultado) =>
            atos.TiposFechadosNaPropriaFase().Contains(resultado, StringComparer.Ordinal)
            && string.Equals(atos.AtoDaAncoraDoRecurso, resultado, StringComparison.Ordinal);
    }
}

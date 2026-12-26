namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

internal static class ConferenciaDasDeclaracoesDoRecurso
{
    internal enum Regra { Impedimento, OutraBanca, Criterio, Redesignacao, Decisao, BancaNaoSeAplica, BancaDivergente, CriteriosDiferentes }

    internal static IReadOnlyList<FieldError> Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas,
        ConferenciasDasBancasPorChave? fases = null, ConferenciasDasBancasPorChave? dasEtapas = null) =>
    [.. Enum.GetValues<Regra>().SelectMany(regra => Causas(cronograma, etapas, regra, fases, dasEtapas))];

    internal static IReadOnlyList<FieldError> Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, Regra regra,
        ConferenciasDasBancasPorChave? fases = null, ConferenciasDasBancasPorChave? dasEtapas = null)
    {
        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);
        ConferenciasDasBancasPorChave conferencias = (fases ?? new([])).Com(dasEtapas ?? new([]));
        return [.. cronograma.Fases.SelectMany((fase, posicao) => fase.Bancas.Declaradas.SelectMany(banca =>
            Recusas(banca, itens, regra, conferencias).Select(erro => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.Posicao}]", erro)))),
            .. etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas.SelectMany(banca =>
                Recusas(banca, itens, regra, conferencias).Select(erro => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{banca.Posicao}]", erro))))];
    }

    private static IEnumerable<DomainError> Recusas(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, Regra regra, ConferenciasDasBancasPorChave conferencias)
    {
        DomainError? erro = regra switch
        {
            Regra.Impedimento when ComImpedimento(banca) => new(BancaErrorCodes.QuemAvaliouComImpedimento, "O recurso não pode ser atribuído a quem avaliou quando essa pessoa está impedida de julgá-lo."),
            Regra.OutraBanca when ComOutraBanca(banca) => new(BancaErrorCodes.QuemAvaliouComOutraBanca, "O recurso não pode ser atribuído a quem avaliou quando outra banca da análise o julga."),
            Regra.Criterio when CriterioNaoSeAplica(banca, itens) => new(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica, "O critério de atribuição não se aplica a uma banca que não julga recurso."),
            Regra.Redesignacao when RedesignacaoNaoSeAplica(banca, itens) => new(BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica, "A presidência não pode redesignar recurso em banca que não o julga."),
            Regra.Decisao when DecisaoPorVotacao(banca, itens, conferencias) => new(BancaErrorCodes.QuemAvaliouSemDecisaoDeUmaPessoa, "O recurso não pode ser atribuído a quem avaliou quando a decisão contestada foi tomada por votação."),
            _ => RecusaDoJulgamento(banca, itens, regra, conferencias),
        };
        return erro is null ? [] : [erro];
    }

    private static DomainError? RecusaDoJulgamento(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, Regra regra, ConferenciasDasBancasPorChave conferencias) => regra switch
    {
        Regra.BancaNaoSeAplica when BancaNaoSeAplica(banca, itens) => new(BancaErrorCodes.BancaQueJulgaORecursoNaoSeAplica, "A declaração da banca que julga o recurso não se aplica a esta banca."),
        Regra.BancaDivergente when BancaDivergente(banca, itens, conferencias) => new(BancaErrorCodes.BancaQueJulgaORecursoDivergente, "As bancas que avaliam o mesmo item e atendem os mesmos candidatos devem declarar a mesma banca que julga o recurso."),
        Regra.CriteriosDiferentes when CriteriosDiferentes(banca, itens, conferencias) => new(BancaErrorCodes.CriteriosDeAtribuicaoDoRecursoDiferentes, "As bancas que julgam o mesmo item e atendem os mesmos candidatos devem declarar o mesmo critério de atribuição do recurso."),
        _ => null,
    };

    private static bool QuemAvaliou(BancaDeclarada banca) => banca.CriterioDeAtribuicaoDoRecurso == CriterioDeAtribuicaoDoRecurso.QuemAvaliou;

    private static bool ComImpedimento(BancaDeclarada banca) => QuemAvaliou(banca) && banca.ImpedeQuemAvaliouDeJulgarORecurso == true;

    private static bool ComOutraBanca(BancaDeclarada banca) => QuemAvaliou(banca) && banca.BancaQueJulgaORecurso == BancaQueJulgaORecurso.OutraBancaDaAnalise;

    private static bool CriterioNaoSeAplica(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        NaoJulgaRecurso(banca, itens) && banca.CriterioDeAtribuicaoDoRecurso is CriterioDeAtribuicaoDoRecurso.QuemAvaliou or CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador;

    private static bool RedesignacaoNaoSeAplica(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        NaoJulgaRecurso(banca, itens) && banca.PresidenciaPodeRedesignarRecurso == true;

    private static bool DecisaoPorVotacao(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, ConferenciasDasBancasPorChave conferencias) =>
        QuemAvaliou(banca) && itens.Any(item => Julga(banca, item) && item.Avaliadoras.Any(avaliadora =>
            avaliadora.Regra?.Modo == ModoDeDeliberacao.ColegiadaComVotacao && CompetenciasSobrepostas(banca, avaliadora, conferencias)));

    private static bool BancaNaoSeAplica(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        banca.BancaQueJulgaORecurso is not null && ((!banca.Tipo.AvaliaOMerito && !itens.Any(item => Avaliou(banca, item))) ||
            itens.Any(item => !item.Indeterminado && Avaliou(banca, item) && item.Nivel is QuemJulgaORecurso.Nivel.BancaDeRecursosDaEtapa or QuemJulgaORecurso.Nivel.BancaDeRecursosDaFase));

    private static bool BancaDivergente(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, ConferenciasDasBancasPorChave conferencias) =>
        itens.Any(item => Avaliou(banca, item) && item.Avaliadoras.Any(outra => outra.Tipo.Codigo == banca.Tipo.Codigo &&
            MesmosCandidatos(banca, outra, conferencias) && outra.BancaQueJulgaORecurso != banca.BancaQueJulgaORecurso));

    private static bool CriteriosDiferentes(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, ConferenciasDasBancasPorChave conferencias) =>
        itens.Any(item => Julga(banca, item) && Julgadoras(item).Any(outra => MesmosCandidatos(banca, outra, conferencias) &&
            outra.CriterioDeAtribuicaoDoRecurso != banca.CriterioDeAtribuicaoDoRecurso));

    private static bool Avaliou(BancaDeclarada banca, QuemJulgaORecurso.ItemJulgado item) =>
        item.Avaliadoras.Any(avaliadora => ReferenceEquals(avaliadora, banca));

    private static bool MesmosCandidatos(BancaDeclarada banca, BancaDeclarada outra, ConferenciasDasBancasPorChave conferencias)
    {
        FiltroDeModalidades filtro = Filtro(banca, conferencias), outro = Filtro(outra, conferencias);
        return banca.CandidatosAtendidos.ToHashSet(StringComparer.Ordinal).SetEquals(outra.CandidatosAtendidos) &&
            ((!filtro.Declarado && !outro.Declarado) || filtro.MesmaCompetencia(outro));
    }

    private static bool CompetenciasSobrepostas(BancaDeclarada banca, BancaDeclarada outra, ConferenciasDasBancasPorChave conferencias)
    {
        FiltroDeModalidades filtro = Filtro(banca, conferencias), outro = Filtro(outra, conferencias);
        return !filtro.Declarado || !outro.Declarado || filtro.EmComumCom(outro).Count > 0;
    }

    private static FiltroDeModalidades Filtro(BancaDeclarada banca, ConferenciasDasBancasPorChave conferencias) =>
        conferencias.Buscar(banca.Chave)?.Filtro ?? FiltroDeModalidades.Ausente;

    private static IEnumerable<BancaDeclarada> Julgadoras(QuemJulgaORecurso.ItemJulgado item) => item.JulgadoPelasAvaliadoras
        ? item.Avaliadoras : item.Decisao.DedicadasDaPrimeiraInstancia.Where(nivel => nivel.Nivel == item.Nivel).SelectMany(static nivel => nivel.Bancas);

    private static bool JulgaRecurso(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        banca.Tipo.JulgaRecurso || itens.Any(item => Julga(banca, item));

    private static bool NaoJulgaRecurso(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        !JulgaRecurso(banca, itens) && !itens.Any(item => item.Indeterminado && Avaliou(banca, item));

    private static bool Julga(BancaDeclarada banca, QuemJulgaORecurso.ItemJulgado item) => !item.Indeterminado &&
        (item.JulgadoPelasAvaliadoras ? item.Avaliadoras.Any(avaliadora => ReferenceEquals(avaliadora, banca)) :
            item.Decisao.DedicadasDaPrimeiraInstancia.Where(nivel => nivel.Nivel == item.Nivel)
                .SelectMany(static nivel => nivel.Bancas).Any(dedicada => ReferenceEquals(dedicada, banca)));
}

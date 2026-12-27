namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

internal static class ConferenciaDasDeclaracoesDoRecurso
{
    internal enum Regra { Forma, Impedimento, OutraBanca, Criterio, Redesignacao, Decisao, BancaNaoSeAplica, BancaDivergente, CriteriosDiferentes }

    internal static IReadOnlyList<FieldError> Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas,
        ConferenciasDasBancasPorChave? fases = null, ConferenciasDasBancasPorChave? dasEtapas = null) =>
    [.. Enum.GetValues<Regra>().SelectMany(regra => Causas(cronograma, etapas, regra, fases, dasEtapas))];

    internal static IReadOnlyList<FieldError> Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, Regra regra,
        ConferenciasDasBancasPorChave? fases = null, ConferenciasDasBancasPorChave? dasEtapas = null)
    {
        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);
        ConferenciasDasBancasPorChave conferencias = (fases ?? new([])).Com(dasEtapas ?? new([]));
        return [.. cronograma.Fases.SelectMany((fase, posicao) => fase.Bancas.Declaradas.SelectMany(banca =>
            Recusas(banca, itens, regra, conferencias).Select(erro => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.Posicao}]{Campo(regra)}", erro)))),
            .. etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas.SelectMany(banca =>
                Recusas(banca, itens, regra, conferencias).Select(erro => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{banca.Posicao}]{Campo(regra)}", erro))))];
    }

    private static string Campo(Regra regra) => regra == Regra.Forma ? ".formaDeAtribuicaoAosAvaliadores" : "";

    private static IEnumerable<DomainError> Recusas(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens, Regra regra, ConferenciasDasBancasPorChave conferencias)
    {
        DomainError? erro = regra switch
        {
            Regra.Forma when JulgaRecurso(banca, itens) && banca.SemVotacaoDoRecurso && banca.FormaDeAtribuicaoAosAvaliadores is null => new(BancaErrorCodes.FormaDeAtribuicaoObrigatoria, "Informe como o recurso é atribuído aos avaliadores."),
            Regra.Impedimento when ComImpedimento(banca) => new(BancaErrorCodes.QuemAvaliouComImpedimento, "O recurso não pode ser atribuído a quem avaliou quando essa pessoa está impedida de julgá-lo."),
            Regra.OutraBanca when ComOutraBanca(banca) => new(BancaErrorCodes.QuemAvaliouComOutraBanca, "O recurso não pode ser atribuído a quem avaliou quando outra banca da análise o julga."),
            Regra.Criterio when CriterioNaoSeAplica(banca, itens) => new(BancaErrorCodes.CriterioDeAtribuicaoDoRecursoNaoSeAplica, "O critério só se aplica à banca que julga recurso de 1ª instância sem votação."),
            Regra.Redesignacao when RedesignacaoNaoSeAplica(banca, itens) => new(BancaErrorCodes.RedesignacaoDeRecursoNaoSeAplica, "A presidência só pode redesignar recurso em banca que o julga em 1ª instância sem votação."),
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
        NaoJulgaIndividualmenteEmPrimeiraInstancia(banca, itens) && banca.CriterioDeAtribuicaoDoRecurso is CriterioDeAtribuicaoDoRecurso.QuemAvaliou or CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador;

    private static bool RedesignacaoNaoSeAplica(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        NaoJulgaIndividualmenteEmPrimeiraInstancia(banca, itens) && banca.PresidenciaPodeRedesignarRecurso == true;

    private static bool NaoJulgaIndividualmenteEmPrimeiraInstancia(BancaDeclarada banca, IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens) =>
        NaoJulgaRecurso(banca, itens) || banca.Tipo.JulgaASegundaInstancia || (JulgaRecurso(banca, itens) && banca.Regra is not null && !banca.SemVotacaoDoRecurso);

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
        return CandidatosEmComum(banca, outra) && (!filtro.Declarado || !outro.Declarado || filtro.EmComumCom(outro).Count > 0);
    }

    private static bool CandidatosEmComum(BancaDeclarada banca, BancaDeclarada outra) =>
        banca.CandidatosAtendidos.Count == 0 || outra.CandidatosAtendidos.Count == 0 ||
        banca.CandidatosAtendidos.Intersect(outra.CandidatosAtendidos, StringComparer.Ordinal).Any();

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

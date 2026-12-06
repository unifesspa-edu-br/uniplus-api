namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RegrasDasModalidadesNasOfertas
{
    /// <summary>
    /// A regra congelada tem a forma que a natureza da modalidade pede no cadastro: toda cláusula de
    /// uma cota da lei exige a opção pelas cotas, e toda cláusula de uma ação afirmativa a recusa, salvo
    /// a que se soma às cotas, que não a cita. A cópia que não a tem não veio do cadastro como ele é
    /// hoje, e a distribuição de vagas tem de ser gravada de novo.
    /// </summary>
    internal static DomainError? RegraIncoerenteComANatureza(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas) =>
        distribuicaoVagas
            .SelectMany(static d => d.Modalidades)
            .FirstOrDefault(static m => m.NaturezaLegal switch
            {
                NaturezaLegalModalidade.CotaReservada => !OpcaoPelasCotasDaLei.TodaClausulaExige(m.RegraDeAplicabilidade, optou: true),
                NaturezaLegalModalidade.AcaoAfirmativa => !OpcaoPelasCotasDaLei.RegraTemAFormaDaAcaoAfirmativa(m.Codigo, m.RegraDeAplicabilidade),
                _ => false,
            }) is { } incoerente
            ? new DomainError(
                ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza,
                $"A regra de aplicabilidade da modalidade {incoerente.Codigo} não tem a forma que a natureza dela pede; grave a distribuição de vagas de novo para copiar a regra do cadastro.")
            : null;

    /// <summary>
    /// A cópia cujo remanejamento não é o que a natureza pede não veio do cadastro como ele é hoje:
    /// a distribuição de vagas tem de ser gravada de novo.
    /// </summary>
    internal static DomainError? RemanejamentoIncoerenteComANatureza(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas) =>
        distribuicaoVagas
            .SelectMany(static d => d.Modalidades)
            .FirstOrDefault(static m => !ModalidadeSelecionada.RemanejamentoCoerenteComANatureza(m.NaturezaLegal, m.RegraRemanejamento)) is { } incoerente
            ? new DomainError(
                ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza,
                $"A regra de remanejamento da modalidade {incoerente.Codigo} não é a que a natureza dela pede; grave a distribuição de vagas de novo para copiar o remanejamento do cadastro.")
            : null;

    /// <summary>
    /// A modalidade tem uma regra de aplicabilidade só no processo, porque é dela que sai quem
    /// concorre a ela (ADR-0144). A gravação e a publicação recusam cópias diferentes.
    /// </summary>
    internal static DomainError? RegraDeAplicabilidadeDivergenteEntreOfertas(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas) =>
        RegraDeAplicabilidadeDivergente(distribuicaoVagas.SelectMany(static d => d.Modalidades));

    internal static DomainError? RegraDeAplicabilidadeDivergente(IEnumerable<ModalidadeSelecionada> modalidades) =>
        modalidades.GroupBy(static m => m.Codigo, StringComparer.Ordinal)
            .FirstOrDefault(static grupo => grupo.Skip(1).Any(m => !m.RegraDeAplicabilidade.MesmoConteudo(grupo.First().RegraDeAplicabilidade)))
            is { } divergente
            ? new DomainError(
                ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente,
                $"A modalidade {divergente.Key} foi copiada com regras de aplicabilidade diferentes em ofertas do processo; grave a distribuição de vagas de novo.")
            : null;
}

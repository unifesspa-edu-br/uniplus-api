namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Ocupa as vagas de uma oferta com a ordem de ocupação, o quadro de remanejamento e a regra do momento da versão publicada.
/// </summary>
public static class OcupacaoDaOferta
{
    private static readonly FrozenDictionary<(string Codigo, string Versao), Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>> RegrasDoMomento =
        new Dictionary<(string, string), Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>>
        {
            { (RegraDoMomentoDoRemanejamento.NaHora.Codigo(), VersoesDasRegrasDoCatalogo.Primeira), RemanejamentoNaHora.Ocupar },
        }.ToFrozenDictionary();

    /// <summary>Se o cálculo conhece a regra de ocupação, de quadro ou de momento naquela versão.</summary>
    public static bool Possui(string codigo, string versao) =>
        ModalidadesDaOferta.ConheceRegra(codigo, versao) || RegrasDoMomento.ContainsKey((codigo, versao));

    /// <param name="ordem">A ordem das pessoas desta oferta.</param>
    /// <param name="modalidadesPorInscricao">As modalidades da oferta em que cada pessoa da ordem concorre.</param>
    /// <param name="vagasQueSobraram">As vagas de cada modalidade que uma ocupação anterior deixou sem candidato; nulo ocupa o quadro inteiro.</param>
    /// <exception cref="InvalidOperationException">
    /// A versão publicada cita regra que o cálculo não conhece, a oferta não é dela ou tem modalidade fora da ordem ou do quadro, ou
    /// uma pessoa da ordem não tem modalidade ou tem modalidade que a oferta não oferece.
    /// </exception>
    public static ResultadoDaOcupacao Ocupar(
        VagasDeclaradas vagas,
        Guid ofertaCursoOrigemId,
        OrdemCalculada ordem,
        IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao,
        IReadOnlyDictionary<string, int>? vagasQueSobraram = null)
    {
        ArgumentNullException.ThrowIfNull(vagas);
        ArgumentNullException.ThrowIfNull(ordem);
        ArgumentNullException.ThrowIfNull(modalidadesPorInscricao);

        return vagas.Preenchimento switch
        {
            null => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.PreenchimentoDasVagas),
            { RegraDoMomento: null } => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.RegraDoMomentoDoRemanejamento),
            { RegraDoMomento: ReferenciaRegra momento } preenchimento => Ocupar(
                AOcupar(ModalidadesDaOferta.NaOrdemDeOcupacao(vagas, preenchimento, ofertaCursoOrigemId), vagasQueSobraram), momento,
                new(Grupos(ordem), modalidadesPorInscricao)),
        };
    }

    private static IReadOnlyList<ModalidadeAOcupar> AOcupar(IReadOnlyList<ModalidadeAOcupar> doQuadro, IReadOnlyDictionary<string, int>? vagasQueSobraram) =>
        vagasQueSobraram is null ? doQuadro : [.. doQuadro.Select(modalidade => modalidade with { Quantidade = vagasQueSobraram[modalidade.Codigo] })];

    private static ResultadoDaOcupacao Ocupar(IReadOnlyList<ModalidadeAOcupar> modalidades, ReferenciaRegra momento, PessoasDaOferta pessoas)
    {
        if (!RegrasDoMomento.TryGetValue((momento.Codigo, momento.Versao), out Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>? ocupar))
        {
            throw ModalidadesDaOferta.RegraDesconhecida(momento);
        }

        ModalidadesDaOferta.ExigirNasPessoas(modalidades, pessoas.Grupos.SelectMany(static grupo => grupo), pessoas.Modalidades);
        return ocupar(modalidades, pessoas);
    }

    private static List<IReadOnlyList<Guid>> Grupos(OrdemCalculada ordem) =>
        [.. ordem.Posicoes.OrderBy(static posicao => posicao.Posicao)
            .GroupBy(static posicao => (posicao.EmpateSemCriterio, SemEmpate: posicao.EmpateSemCriterio is null ? posicao.Posicao : 0))
            .Select(static grupo => grupo.Select(static posicao => posicao.InscricaoId).ToList())];
}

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
    // Todas estas regras têm o mesmo sentido, percorrer a lista da versão publicada. Cada uma é escrita aqui, com a versão, para que
    // uma regra ou versão nova pare o cálculo até alguém conferir que ela também tem esse sentido.
    private static readonly FrozenSet<(string Codigo, string Versao)> RegrasDaListaPublicada = new[]
    {
        (RegraDeOcupacaoDasVagas.Lei12711.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), VersoesDasRegrasDoCatalogo.Segunda),
        (RegraDeOcupacaoDasVagas.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOcupacaoDasVagas.PorAcrescimoIndigenaEQuilombola.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDoQuadroDeRemanejamento.Lei12711.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDoQuadroDeRemanejamento.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDoQuadroDeRemanejamento.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDoQuadroDeRemanejamento.PorAcrescimoIndigenaEQuilombola.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
        (RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo(), VersoesDasRegrasDoCatalogo.Primeira),
    }.ToFrozenSet();

    private static readonly FrozenDictionary<(string Codigo, string Versao), Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>> RegrasDoMomento =
        new Dictionary<(string, string), Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>>
        {
            { (RegraDoMomentoDoRemanejamento.NaHora.Codigo(), VersoesDasRegrasDoCatalogo.Primeira), RemanejamentoNaHora.Ocupar },
        }.ToFrozenDictionary();

    /// <summary>Se o cálculo conhece a regra de ocupação, de quadro ou de momento naquela versão.</summary>
    public static bool Possui(string codigo, string versao) =>
        RegrasDaListaPublicada.Contains((codigo, versao)) || RegrasDoMomento.ContainsKey((codigo, versao));

    /// <param name="ordem">A ordem das pessoas desta oferta.</param>
    /// <param name="modalidadesPorInscricao">As modalidades da oferta em que cada pessoa da ordem concorre.</param>
    /// <exception cref="InvalidOperationException">
    /// A versão publicada cita regra que o cálculo não conhece, a oferta não é dela ou tem modalidade fora da ordem ou do quadro, ou
    /// uma pessoa da ordem não tem modalidade ou tem modalidade que a oferta não oferece.
    /// </exception>
    public static ResultadoDaOcupacao Ocupar(
        VagasDeclaradas vagas,
        Guid ofertaCursoOrigemId,
        OrdemCalculada ordem,
        IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao)
    {
        ArgumentNullException.ThrowIfNull(vagas);
        ArgumentNullException.ThrowIfNull(ordem);
        ArgumentNullException.ThrowIfNull(modalidadesPorInscricao);

        return vagas.Preenchimento switch
        {
            null => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.PreenchimentoDasVagas),
            { RegraDoMomento: null } => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.RegraDoMomentoDoRemanejamento),
            { RegraDoMomento: ReferenciaRegra momento } preenchimento => Ocupar(
                preenchimento, momento, OfertaDe(vagas, ofertaCursoOrigemId), new(Grupos(ordem), modalidadesPorInscricao)),
        };
    }

    private static ResultadoDaOcupacao Ocupar(
        PreenchimentoDasVagas preenchimento, ReferenciaRegra momento, ConfiguracaoDistribuicaoVagas oferta, PessoasDaOferta pessoas)
    {
        ExigirRegraConhecida(preenchimento.RegraDeOcupacao);
        ExigirRegraConhecida(preenchimento.RegraDoQuadro);
        if (!RegrasDoMomento.TryGetValue((momento.Codigo, momento.Versao), out Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>? ocupar))
        {
            throw RegraDesconhecida(momento);
        }

        IReadOnlyList<ModalidadeAOcupar> modalidades = ModalidadesNaOrdem(preenchimento, oferta);
        ExigirModalidadesDaOferta(modalidades, pessoas);
        return ocupar(modalidades, pessoas);
    }

    private static void ExigirRegraConhecida(ReferenciaRegra regra)
    {
        if (!RegrasDaListaPublicada.Contains((regra.Codigo, regra.Versao)))
        {
            throw RegraDesconhecida(regra);
        }
    }

    private static InvalidOperationException RegraDesconhecida(ReferenciaRegra regra) =>
        new($"O cálculo da ocupação não conhece a regra {regra.Codigo}, versão {regra.Versao}.");

    private static ConfiguracaoDistribuicaoVagas OfertaDe(VagasDeclaradas vagas, Guid ofertaCursoOrigemId) =>
        vagas.DistribuicaoVagas.SingleOrDefault(oferta => oferta.OfertaCursoOrigemId == ofertaCursoOrigemId)
            ?? throw new InvalidOperationException($"A oferta {ofertaCursoOrigemId} não está na versão publicada.");

    // A ordem é a do processo inteiro: a modalidade que esta oferta não tem fica de fora.
    private static List<ModalidadeAOcupar> ModalidadesNaOrdem(PreenchimentoDasVagas preenchimento, ConfiguracaoDistribuicaoVagas oferta)
    {
        Dictionary<string, int> quantidades = oferta.VagasOfertadas.ToDictionary(
            static vaga => vaga.ModalidadeCodigo, static vaga => vaga.Quantidade, StringComparer.Ordinal);
        List<ModalidadeAOcupar> modalidades = [.. preenchimento.OrdemDeOcupacao
            .Where(posicao => quantidades.ContainsKey(posicao.ModalidadeCodigo))
            .Join(preenchimento.Linhas, static posicao => posicao.ModalidadeCodigo, static linha => linha.ModalidadeCodigo,
                (posicao, linha) => new ModalidadeAOcupar(posicao.ModalidadeCodigo, quantidades[posicao.ModalidadeCodigo],
                    [.. linha.Destinos.Select(static destino => destino.ModalidadeCodigo)]), StringComparer.Ordinal)];

        string[] ausentes = [.. quantidades.Keys.Except(modalidades.Select(static modalidade => modalidade.Codigo), StringComparer.Ordinal)];
        return ausentes.Length == 0
            ? modalidades
            : throw new InvalidOperationException($"Modalidades da oferta fora da ordem de ocupação ou do quadro de remanejamento: {string.Join(", ", ausentes)}.");
    }

    private static void ExigirModalidadesDaOferta(IReadOnlyList<ModalidadeAOcupar> modalidades, PessoasDaOferta pessoas)
    {
        HashSet<string> daOferta = modalidades.Select(static modalidade => modalidade.Codigo).ToHashSet(StringComparer.Ordinal);
        foreach (Guid pessoa in pessoas.Grupos.SelectMany(static grupo => grupo))
        {
            if (!pessoas.Modalidades.TryGetValue(pessoa, out IReadOnlySet<string>? concorre) || concorre.Count == 0 || !concorre.All(daOferta.Contains))
            {
                throw new InvalidOperationException($"A inscrição {pessoa} não tem modalidade ou tem modalidade que a oferta não oferece.");
            }
        }
    }

    private static List<IReadOnlyList<Guid>> Grupos(OrdemCalculada ordem) =>
        [.. ordem.Posicoes.OrderBy(static posicao => posicao.Posicao)
            .GroupBy(static posicao => (posicao.EmpateSemCriterio, SemEmpate: posicao.EmpateSemCriterio is null ? posicao.Posicao : 0))
            .Select(static grupo => grupo.Select(static posicao => posicao.InscricaoId).ToList())];
}

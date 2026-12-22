namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades de uma oferta, na ordem de ocupação da versão publicada.</summary>
internal static class ModalidadesDaOferta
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

    internal static bool ConheceRegra(string codigo, string versao) => RegrasDaListaPublicada.Contains((codigo, versao));

    /// <exception cref="InvalidOperationException">
    /// A versão publicada cita regra que o cálculo não conhece, a oferta não é dela ou tem modalidade fora da ordem ou do quadro.
    /// </exception>
    internal static IReadOnlyList<ModalidadeAOcupar> NaOrdemDeOcupacao(VagasDeclaradas vagas, PreenchimentoDasVagas preenchimento, Guid ofertaCursoOrigemId)
    {
        ExigirRegraConhecida(preenchimento.RegraDeOcupacao);
        ExigirRegraConhecida(preenchimento.RegraDoQuadro);
        return NaOrdemDeOcupacao(preenchimento, OfertaDe(vagas, ofertaCursoOrigemId));
    }

    /// <exception cref="InvalidOperationException">Uma das pessoas não tem modalidade ou tem modalidade que a oferta não oferece.</exception>
    internal static void ExigirNasPessoas(
        IReadOnlyList<ModalidadeAOcupar> modalidades, IEnumerable<Guid> pessoas, IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao)
    {
        HashSet<string> daOferta = modalidades.Select(static modalidade => modalidade.Codigo).ToHashSet(StringComparer.Ordinal);
        foreach (Guid pessoa in pessoas)
        {
            if (!modalidadesPorInscricao.TryGetValue(pessoa, out IReadOnlySet<string>? concorre) || concorre.Count == 0 || !concorre.All(daOferta.Contains))
            {
                throw new InvalidOperationException($"A inscrição {pessoa} não tem modalidade ou tem modalidade que a oferta não oferece.");
            }
        }
    }

    private static void ExigirRegraConhecida(ReferenciaRegra regra)
    {
        if (!ConheceRegra(regra.Codigo, regra.Versao))
        {
            throw RegraDesconhecida(regra);
        }
    }

    internal static InvalidOperationException RegraDesconhecida(ReferenciaRegra regra) =>
        new($"O cálculo não conhece a regra {regra.Codigo}, versão {regra.Versao}.");

    private static ConfiguracaoDistribuicaoVagas OfertaDe(VagasDeclaradas vagas, Guid ofertaCursoOrigemId) =>
        vagas.DistribuicaoVagas.SingleOrDefault(oferta => oferta.OfertaCursoOrigemId == ofertaCursoOrigemId)
            ?? throw new InvalidOperationException($"A oferta {ofertaCursoOrigemId} não está na versão publicada.");

    // A ordem é a do processo inteiro: a modalidade que esta oferta não tem fica de fora.
    private static List<ModalidadeAOcupar> NaOrdemDeOcupacao(PreenchimentoDasVagas preenchimento, ConfiguracaoDistribuicaoVagas oferta)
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
}

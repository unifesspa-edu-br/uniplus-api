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
    private static readonly FrozenDictionary<(string Codigo, string Versao), FormaDeOcupar> RegrasDoMomento = new Dictionary<(string, string), FormaDeOcupar>
    {
        [(RegraDoMomentoDoRemanejamento.NaHora.Codigo(), VersoesDasRegrasDoCatalogo.Primeira)] = new(RemanejamentoNaHora.Ocupar, RemanejaASobraNoFim: false),
        [(RegraDoMomentoDoRemanejamento.DepoisDaSegundaOpcao.Codigo(), VersoesDasRegrasDoCatalogo.Primeira)] = new(OcupacaoNaPropriaModalidade.Ocupar, RemanejaASobraNoFim: true),
    }.ToFrozenDictionary();

    /// <summary>Se o cálculo conhece a regra de ocupação, de quadro ou de momento naquela versão.</summary>
    public static bool Possui(string codigo, string versao) =>
        ModalidadesDaOferta.ConheceRegra(codigo, versao) || RegrasDoMomento.ContainsKey((codigo, versao));

    /// <summary>Se a vaga que ninguém ocupou nas duas opções de curso ainda é remanejada, com <see cref="RemanejarASobra"/>.</summary>
    /// <exception cref="InvalidOperationException">A versão publicada não declara a regra do momento, ou o cálculo não a conhece.</exception>
    internal static bool RemanejaASobraNoFim(VagasDeclaradas vagas) =>
        FormaDe(vagas.Preenchimento?.RegraDoMomento ?? throw new InvalidOperationException("A versão publicada não declara a regra do momento do remanejamento.")).RemanejaASobraNoFim;

    /// <summary>Oferece as vagas que sobraram também aos destinos do quadro de remanejamento, na ordem dele.</summary>
    /// <inheritdoc cref="Ocupar(VagasDeclaradas, Guid, OrdemCalculada, IReadOnlyDictionary{Guid, IReadOnlySet{string}}, IReadOnlyDictionary{string, int})"/>
    internal static ResultadoDaOcupacao RemanejarASobra(
        VagasDeclaradas vagas,
        Guid ofertaCursoOrigemId,
        OrdemCalculada ordem,
        IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidadesPorInscricao,
        IReadOnlyDictionary<string, int> vagasQueSobraram) =>
        Ocupar(vagas, ofertaCursoOrigemId, new(Grupos(ordem), modalidadesPorInscricao), vagasQueSobraram, static _ => RemanejamentoNaHora.Ocupar);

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

        return Ocupar(vagas, ofertaCursoOrigemId, new(Grupos(ordem), modalidadesPorInscricao), vagasQueSobraram, static momento => FormaDe(momento).Ocupar);
    }

    private static ResultadoDaOcupacao Ocupar(
        VagasDeclaradas vagas,
        Guid ofertaCursoOrigemId,
        PessoasDaOferta pessoas,
        IReadOnlyDictionary<string, int>? vagasQueSobraram,
        Func<ReferenciaRegra, Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao>> formaDoMomento) => vagas.Preenchimento switch
        {
            null => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.PreenchimentoDasVagas),
            { RegraDoMomento: null } => new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.RegraDoMomentoDoRemanejamento),
            { RegraDoMomento: ReferenciaRegra momento } preenchimento => Ocupar(
                AOcupar(ModalidadesDaOferta.NaOrdemDeOcupacao(vagas, preenchimento, ofertaCursoOrigemId), vagasQueSobraram), pessoas, formaDoMomento(momento)),
        };

    private static IReadOnlyList<ModalidadeAOcupar> AOcupar(IReadOnlyList<ModalidadeAOcupar> doQuadro, IReadOnlyDictionary<string, int>? vagasQueSobraram) =>
        vagasQueSobraram is null ? doQuadro : [.. doQuadro.Select(modalidade => modalidade with { Quantidade = vagasQueSobraram[modalidade.Codigo] })];

    private static FormaDeOcupar FormaDe(ReferenciaRegra momento) =>
        RegrasDoMomento.GetValueOrDefault((momento.Codigo, momento.Versao)) ?? throw ModalidadesDaOferta.RegraDesconhecida(momento);

    private static ResultadoDaOcupacao Ocupar(
        IReadOnlyList<ModalidadeAOcupar> modalidades, PessoasDaOferta pessoas, Func<IReadOnlyList<ModalidadeAOcupar>, PessoasDaOferta, ResultadoDaOcupacao> ocupar)
    {
        ModalidadesDaOferta.ExigirNasPessoas(modalidades, pessoas.Grupos.SelectMany(static grupo => grupo), pessoas.Modalidades);
        return ocupar(modalidades, pessoas);
    }

    private static List<IReadOnlyList<Guid>> Grupos(OrdemCalculada ordem) =>
        [.. ordem.Posicoes.OrderBy(static posicao => posicao.Posicao)
            .GroupBy(static posicao => (posicao.EmpateSemCriterio, SemEmpate: posicao.EmpateSemCriterio is null ? posicao.Posicao : 0))
            .Select(static grupo => grupo.Select(static posicao => posicao.InscricaoId).ToList())];
}

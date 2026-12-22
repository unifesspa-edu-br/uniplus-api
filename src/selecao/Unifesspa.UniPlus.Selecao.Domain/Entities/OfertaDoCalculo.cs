namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>O resultado de uma oferta de curso num cálculo da classificação registrado.</summary>
public sealed class OfertaDoCalculo
{
    private readonly List<VagasDaOfertaNoCalculo> _vagas = [];
    private readonly List<ParticipacaoNoCalculo> _participacoes = [];

    public Guid CalculoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }
    public SituacaoDaOfertaNoCalculo Situacao { get; private init; }

    /// <summary>Uma por modalidade da oferta.</summary>
    public IReadOnlyCollection<VagasDaOfertaNoCalculo> Vagas => _vagas.AsReadOnly();

    /// <summary>Todas as pessoas que escolheram a oferta, inclusive as eliminadas.</summary>
    public IReadOnlyCollection<ParticipacaoNoCalculo> Participacoes => _participacoes.AsReadOnly();

    private OfertaDoCalculo()
    {
    }

    /// <param name="lista">A lista de espera da oferta; nula quando o cálculo não montou nenhuma.</param>
    /// <exception cref="ArgumentException">Há vaga ou colocação de quem não participa da oferta, ou participante sem modalidade ou com modalidade que não é dela.</exception>
    internal static OfertaDoCalculo Registrar(CalculoDaClassificacao calculo, ClassificacaoDaOferta oferta, ListaDeEsperaMontada? lista, Guid etapaId)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(oferta);
        ExigirParticipacao(oferta, lista);
        ExigirModalidadesDaOferta(oferta);
        OfertaDoCalculo registrada = new()
        {
            CalculoId = calculo.Id,
            OfertaCursoOrigemId = oferta.OfertaCursoOrigemId,
            Situacao = oferta.Situacao,
        };
        registrada._vagas.AddRange(oferta.Vagas.Select(vagas => VagasDaOfertaNoCalculo.Registrar(registrada, vagas)));
        registrada.RegistrarParticipacoes(oferta, lista, etapaId);
        return registrada;
    }

    private void RegistrarParticipacoes(ClassificacaoDaOferta oferta, ListaDeEsperaMontada? lista, Guid etapaId)
    {
        Dictionary<Guid, VagaPreenchida> vagas = oferta.Preenchidas.ToDictionary(static vaga => vaga.InscricaoId);
        ILookup<Guid, (string Modalidade, ColocacaoNaListaDeEspera Colocacao)> colocacoes = Colocacoes(lista).ToLookup(static item => item.Colocacao.InscricaoId);
        _participacoes.AddRange(oferta.Participacoes.Select(participacao => ParticipacaoNoCalculo.Registrar(
            this, participacao, etapaId, vagas.GetValueOrDefault(participacao.InscricaoId), colocacoes[participacao.InscricaoId])));
    }

    // Quem tem vaga ou colocação sem participação ficaria fora do registro sem ninguém saber.
    private static void ExigirParticipacao(ClassificacaoDaOferta oferta, ListaDeEsperaMontada? lista)
    {
        HashSet<Guid> participantes = [.. oferta.Participacoes.Select(static participacao => participacao.InscricaoId)];
        foreach (Guid inscricao in oferta.Preenchidas.Select(static vaga => vaga.InscricaoId).Concat(Colocacoes(lista).Select(static item => item.Colocacao.InscricaoId)))
        {
            if (!participantes.Contains(inscricao))
                throw new ArgumentException($"A inscrição {inscricao} não participa da oferta {oferta.OfertaCursoOrigemId}.", nameof(oferta));
        }
    }

    // O banco não confere cada código da lista contra as modalidades da oferta.
    private static void ExigirModalidadesDaOferta(ClassificacaoDaOferta oferta)
    {
        HashSet<string> daOferta = oferta.Vagas.Select(static vagas => vagas.Modalidade).ToHashSet(StringComparer.Ordinal);
        ParticipacaoNaClassificacao? recusada = oferta.Participacoes
            .FirstOrDefault(participacao => participacao.Modalidades.Count == 0 || !participacao.Modalidades.All(daOferta.Contains));
        if (recusada is not null)
            throw new ArgumentException($"A inscrição {recusada.InscricaoId} não tem modalidade ou tem modalidade que a oferta não oferece.", nameof(oferta));
    }

    private static IEnumerable<(string Modalidade, ColocacaoNaListaDeEspera Colocacao)> Colocacoes(ListaDeEsperaMontada? lista) =>
        lista?.Modalidades.SelectMany(static modalidade => modalidade.Colocacoes.Select(colocacao => (modalidade.Modalidade, colocacao))) ?? [];
}

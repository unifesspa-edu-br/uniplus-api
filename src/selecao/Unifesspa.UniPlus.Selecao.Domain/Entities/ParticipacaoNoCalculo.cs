namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O resultado de uma pessoa candidata numa oferta de curso que escolheu, num cálculo registrado.</summary>
public sealed class ParticipacaoNoCalculo
{
    private readonly List<string> _modalidades = [];
    private readonly List<EdicaoComparadaNaNota> _edicoes = [];
    private readonly List<ColocacaoNaListaDoCalculo> _colocacoes = [];

    public Guid CalculoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }

    /// <summary>1 para a 1ª opção de curso, 2 para a 2ª.</summary>
    public int NumeroDaOpcao { get; private init; }

    /// <summary>Os códigos das modalidades em que a pessoa concorria na oferta quando o cálculo foi feito, inclusive se foi eliminada.</summary>
    public IReadOnlyList<string> Modalidades => _modalidades.AsReadOnly();

    public SituacaoDaParticipacao Situacao { get; private init; }

    /// <summary>Nula só para quem foi eliminado, como a nota sem o acréscimo, o acréscimo e a posição.</summary>
    public decimal? NotaFinal { get; private init; }

    public decimal? NotaSemAcrescimo { get; private init; }
    public bool? AcrescimoAplicado { get; private init; }

    /// <summary>A posição entre todas as pessoas do curso, com a 1ª e a 2ª opção juntas; por si só, não indica vaga.</summary>
    public int? Posicao { get; private init; }

    /// <summary>O número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; nulo sem empate.</summary>
    public int? EmpateSemCriterio { get; private init; }

    /// <summary>
    /// O critério do edital que separou a pessoa da que está na posição anterior; nulo para a primeira posição, para quem foi eliminado, quando
    /// foi a nota que as separou e entre pessoas do mesmo empate sem critério.
    /// </summary>
    public CriterioQueDesempatou? Desempate { get; private init; }

    public bool EmDisputaPelaUltimaVaga { get; private init; }

    /// <summary>Todas as edições do ENEM que a pessoa indicou, inclusive as eliminadas e as sem resultado.</summary>
    public IReadOnlyCollection<EdicaoComparadaNaNota> Edicoes => _edicoes.AsReadOnly();

    /// <summary>A vaga que a pessoa ocupou nesta oferta; nula quando não ocupou nenhuma.</summary>
    public ClassificadoNaVaga? Vaga { get; private set; }

    /// <summary>As colocações na lista de espera, uma por modalidade em que a pessoa espera vaga.</summary>
    public IReadOnlyCollection<ColocacaoNaListaDoCalculo> Colocacoes => _colocacoes.AsReadOnly();

    private ParticipacaoNoCalculo()
    {
    }

    /// <param name="vaga">A vaga da pessoa nesta oferta; nula quando ela não ocupou nenhuma.</param>
    /// <param name="colocacoes">As colocações da pessoa na lista de espera da oferta, com a modalidade de cada uma.</param>
    internal static ParticipacaoNoCalculo Registrar(
        OfertaDoCalculo oferta, ParticipacaoNaClassificacao participacao, Guid etapaId, VagaPreenchida? vaga,
        IEnumerable<(string Modalidade, ColocacaoNaListaDeEspera Colocacao)> colocacoes)
    {
        ArgumentNullException.ThrowIfNull(oferta);
        ArgumentNullException.ThrowIfNull(participacao);
        ParticipacaoNoCalculo registrada = new(participacao)
        {
            CalculoId = oferta.CalculoId,
            OfertaCursoOrigemId = oferta.OfertaCursoOrigemId,
        };
        registrada._edicoes.AddRange(participacao.Edicoes.Comparadas.Select(comparada =>
            EdicaoComparadaNaNota.Registrar(registrada, etapaId, comparada, participacao.Edicoes.Usada)));
        registrada.Vaga = vaga is null ? null : ClassificadoNaVaga.Registrar(registrada, vaga);
        registrada._colocacoes.AddRange(colocacoes.Select(item => ColocacaoNaListaDoCalculo.Registrar(registrada, item.Modalidade, item.Colocacao)));
        return registrada;
    }

    private ParticipacaoNoCalculo(ParticipacaoNaClassificacao participacao)
    {
        InscricaoId = participacao.InscricaoId;
        NumeroDaOpcao = participacao.NumeroDaOpcao;
        _modalidades.AddRange(participacao.Modalidades);
        Situacao = participacao.Situacao;
        NotaFinal = participacao.Nota?.Valor;
        NotaSemAcrescimo = participacao.Nota?.SemAcrescimo;
        AcrescimoAplicado = participacao.Nota?.AcrescimoAplicado;
        Posicao = participacao.Posicao?.Posicao;
        EmpateSemCriterio = participacao.Posicao?.EmpateSemCriterio;
        // Uma cópia para cada registro: o EF Core não aceita o mesmo objeto em duas participações.
        Desempate = participacao.Posicao?.Desempate is { } desempate ? desempate with { } : null;
        EmDisputaPelaUltimaVaga = participacao.EmDisputaPelaUltimaVaga;
    }
}

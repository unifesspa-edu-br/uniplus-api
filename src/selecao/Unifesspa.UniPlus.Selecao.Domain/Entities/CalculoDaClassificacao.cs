namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um cálculo da classificação do processo inteiro, registrado para um item do edital (ADR-0196): quem calculou, sobre que entradas, o
/// resultado de cada oferta de curso e o de cada inscrição. Calcular de novo cria outro registro; este nunca é alterado.
/// </summary>
public sealed class CalculoDaClassificacao : IForensicEntity
{
    private readonly List<OfertaDoCalculo> _ofertas = [];
    private readonly List<InscricaoNoCalculo> _inscricoes = [];

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid VersaoConfiguracaoId { get; private init; }
    public string ItemDoEdital { get; private init; } = null!;
    public int CicloDoItem { get; private init; }

    /// <summary>A partir de 1, em sequência no mesmo item e ciclo: o de maior número é o mais recente.</summary>
    public int NumeroDoCalculo { get; private init; }

    /// <summary>A versão da forma de calcular, de <see cref="VersaoDoCalculoDaClassificacao"/>.</summary>
    public int VersaoDoCalculo { get; private init; }

    public SituacaoDoCalculo Situacao { get; private init; }
    public string ResumoDasEntradas { get; private init; } = null!;

    /// <summary>Igual em dois cálculos com o mesmo resultado: não inclui nada que identifique o próprio cálculo.</summary>
    public string ResumoDoResultado { get; private init; } = null!;

    public DateTimeOffset CalculadoEm { get; private init; }
    public string CalculadoPorConta { get; private init; } = null!;
    public string? CalculadoPorNome { get; private init; }

    /// <summary>Todas as ofertas de curso da versão publicada, inclusive as que ninguém escolheu.</summary>
    public IReadOnlyCollection<OfertaDoCalculo> Ofertas => _ofertas.AsReadOnly();

    /// <summary>Uma por inscrição que participa de alguma oferta de curso.</summary>
    public IReadOnlyCollection<InscricaoNoCalculo> Inscricoes => _inscricoes.AsReadOnly();

    /// <summary>O item do edital de que este cálculo é, no ciclo em que foi feito.</summary>
    public OcorrenciaDoItemDoEdital OcorrenciaDoItem() => OcorrenciaDoItemDoEdital.Criar(ProcessoSeletivoId, ItemDoEdital, CicloDoItem);

    // Construtor de materialização do EF Core.
    private CalculoDaClassificacao()
    {
    }

    /// <exception cref="ArgumentException">
    /// O resultado não pode ser registrado: não está concluído nem interrompido por empate, tem oferta sem conclusão ou sem lista de
    /// espera num cálculo concluído, dá mais de uma vaga à mesma inscrição ou tem nota com mais casas do que as gravadas.
    /// </exception>
    public static CalculoDaClassificacao Registrar(
        OcorrenciaDoItemDoEdital item, int numeroDoCalculo, IdentificacaoDasEntradas entradas, ClassificacaoCalculada resultado, AutoriaDoRegistro autoria)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDoCalculo, 1);
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        ExigirUmaVagaPorInscricao(resultado);
        ExigirNotasNaEscala(resultado);
        CalculoDaClassificacao calculo = new(item, numeroDoCalculo, entradas, resultado, autoria);
        calculo.RegistrarOfertas(resultado, entradas.EtapaId);
        calculo.RegistrarInscricoes(resultado);
        return calculo;
    }

    private CalculoDaClassificacao(
        OcorrenciaDoItemDoEdital item, int numeroDoCalculo, IdentificacaoDasEntradas entradas, ClassificacaoCalculada resultado, AutoriaDoRegistro autoria)
    {
        ProcessoSeletivoId = item.ProcessoSeletivoId;
        VersaoConfiguracaoId = entradas.VersaoConfiguracaoId;
        ItemDoEdital = item.ItemDoEdital;
        CicloDoItem = item.CicloDoItem;
        NumeroDoCalculo = numeroDoCalculo;
        VersaoDoCalculo = VersaoDoCalculoDaClassificacao.Atual;
        Situacao = SituacaoDe(resultado);
        ResumoDasEntradas = entradas.Resumo;
        ResumoDoResultado = ProcessosSeletivos.ClassificacaoDasInscricoes.ResumoDoResultado.De(resultado);
        CalculadoEm = autoria.RegistradoEm;
        CalculadoPorConta = autoria.RegistradoPor;
        CalculadoPorNome = autoria.RegistradoPorNome;
    }

    /// <summary>Se a pessoa participa do cálculo no curso informado.</summary>
    /// <remarks>O cálculo precisa vir com as participações da inscrição.</remarks>
    public bool Participa(PessoaNoCurso pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return _ofertas.Where(oferta => oferta.OfertaCursoOrigemId == pessoa.OfertaCursoOrigemId)
            .SelectMany(static oferta => oferta.Participacoes)
            .Any(participacao => participacao.InscricaoId == pessoa.InscricaoId);
    }

    /// <summary>
    /// A recusa de quem só pode agir sobre um cálculo que chegou ao fim: diz quantos cursos pararam num empate e quantas vagas ficaram sem
    /// cálculo. Nula quando ele chegou.
    /// </summary>
    /// <remarks>O cálculo precisa vir com todas as ofertas e as vagas delas.</remarks>
    public DomainError? RecusaPorNaoTerChegadoAoFim()
    {
        if (Situacao == SituacaoDoCalculo.Concluido)
            return null;
        int comEmpate = _ofertas.Count(static oferta => oferta.Situacao == SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate);
        int naoCalculadas = _ofertas.SelectMany(static oferta => oferta.Vagas).Sum(static vagas => vagas.NaoCalculadas);
        return new(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim,
            $"Há {comEmpate} curso(s) com empate sem decisão na última vaga e {naoCalculadas} vaga(s) não calculada(s).");
    }

    private void RegistrarOfertas(ClassificacaoCalculada resultado, Guid etapaId)
    {
        Dictionary<Guid, ListaDeEsperaMontada> listas = ListasPorOferta(resultado);
        _ofertas.AddRange(resultado.Ofertas.Select(oferta => OfertaDoCalculo.Registrar(
            this, oferta, listas.GetValueOrDefault(oferta.OfertaCursoOrigemId), etapaId)));
    }

    // Depois das ofertas: o sentido e a vaga de cada inscrição saem das participações registradas nelas.
    private void RegistrarInscricoes(ClassificacaoCalculada resultado)
    {
        IReadOnlyDictionary<Guid, string> resumos = ResumoDaSituacaoDaInscricao.De(resultado);
        _inscricoes.AddRange(_ofertas.SelectMany(static oferta => oferta.Participacoes)
            .GroupBy(static participacao => participacao.InscricaoId)
            .Select(participacoes => InscricaoNoCalculo.Registrar(this, participacoes, resumos[participacoes.Key])));
    }

    private static SituacaoDoCalculo SituacaoDe(ClassificacaoCalculada resultado) => resultado switch
    {
        ClassificacaoConcluida when resultado.Ofertas.Any(static oferta => oferta.Situacao != SituacaoDaOfertaNoCalculo.Concluida) =>
            throw new ArgumentException("O cálculo concluído tem oferta de curso não concluída.", nameof(resultado)),
        ClassificacaoConcluida or ClassificacaoInterrompidaPorEmpate => resultado.Situacao,
        _ => throw new ArgumentException("Só se registra o cálculo concluído ou interrompido por empate.", nameof(resultado)),
    };

    // Uma lista a menos seria lida como oferta em que ninguém espera vaga, e uma a mais se perderia.
    private static Dictionary<Guid, ListaDeEsperaMontada> ListasPorOferta(ClassificacaoCalculada resultado)
    {
        if (resultado is not ClassificacaoConcluida concluida)
            return [];
        return concluida.ListasDeEspera.Select(static lista => lista.OfertaCursoOrigemId).Order()
            .SequenceEqual(concluida.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId).Order())
            ? concluida.ListasDeEspera.ToDictionary(static lista => lista.OfertaCursoOrigemId)
            : throw new ArgumentException("O cálculo concluído precisa de uma lista de espera para cada oferta de curso.", nameof(resultado));
    }

    private static void ExigirUmaVagaPorInscricao(ClassificacaoCalculada resultado)
    {
        HashSet<Guid> comVaga = [];
        foreach (Guid inscricao in resultado.Ofertas.SelectMany(static oferta => oferta.Preenchidas).Select(static vaga => vaga.InscricaoId))
        {
            if (!comVaga.Add(inscricao))
                throw new ArgumentException($"A inscrição {inscricao} tem mais de uma vaga.", nameof(resultado));
        }
    }

    // A coluna arredondaria em silêncio a nota com casas a mais, e o registro deixaria de ser o resultado calculado.
    private static void ExigirNotasNaEscala(ClassificacaoCalculada resultado)
    {
        ParticipacaoNaClassificacao? alemDaEscala = resultado.Ofertas.SelectMany(static oferta => oferta.Participacoes)
            .FirstOrDefault(static participacao => Notas(participacao).Any(NotaFinal.TemCasasAlemDaEscala));
        if (alemDaEscala is not null)
            throw new ArgumentException($"A inscrição {alemDaEscala.InscricaoId} tem nota com mais de {NotaFinal.Escala} casas decimais.", nameof(resultado));
    }

    private static IEnumerable<decimal> Notas(ParticipacaoNaClassificacao participacao) =>
        participacao.Edicoes.Comparadas.Select(static edicao => edicao.Nota).Append(participacao.Nota)
            .OfType<NotaFinalDaOferta>()
            .SelectMany(static nota => new[] { nota.Valor, nota.SemAcrescimo });
}

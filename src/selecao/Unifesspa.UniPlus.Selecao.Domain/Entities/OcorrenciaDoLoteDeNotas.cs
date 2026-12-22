namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O que não virou nota ao importar um lote. O inscrito é identificado pela inscrição. A linha de quem
/// não é inscrito guarda o número da linha, o CPF só mascarado, o nome e o sexo que o arquivo traz,
/// para achá-la e reconhecer a pessoa; o CPF completo nunca é gravado.
/// </summary>
public sealed class OcorrenciaDoLoteDeNotas : IForensicEntity
{
    /// <summary>O tamanho máximo do nome gravado na linha sem inscrito.</summary>
    public const int TamanhoMaximoDoNome = 200;

    private readonly List<LinhaDoConflitoDoRetorno> _linhasDoConflito = [];

    public IReadOnlyCollection<LinhaDoConflitoDoRetorno> LinhasDoConflito => _linhasDoConflito.AsReadOnly();

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid LoteId { get; private init; }

    public TipoDeOcorrenciaDoLote Tipo { get; private init; }

    public Guid? InscricaoId { get; private init; }

    public int[]? NumerosDasLinhas { get; private init; }

    /// <summary>O CPF já mascarado da linha sem inscrito; nulo nos demais tipos.</summary>
    public string? CpfMascarado { get; private init; }

    /// <summary>O nome que o arquivo traz para a linha sem inscrito; nulo nos demais tipos e quando a célula veio vazia.</summary>
    public string? Nome { get; private init; }

    /// <summary>O sexo (<c>F</c> ou <c>M</c>) que o arquivo traz para a linha sem inscrito; nulo nos demais tipos, quando a célula veio vazia ou se o formato não traz a coluna.</summary>
    public string? Sexo { get; private init; }

    // Construtor de materialização do EF Core.
    private OcorrenciaDoLoteDeNotas()
    {
    }

    public static OcorrenciaDoLoteDeNotas LinhaSemInscrito(Guid loteId, int numeroDaLinha, string cpfMascarado, string? nome, string? sexo)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(loteId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroDaLinha, 1);
        ConferirCpfMascarado(cpfMascarado);

        return new OcorrenciaDoLoteDeNotas
        {
            LoteId = loteId,
            Tipo = TipoDeOcorrenciaDoLote.LinhaSemInscrito,
            NumerosDasLinhas = [numeroDaLinha],
            CpfMascarado = cpfMascarado,
            Nome = nome,
            Sexo = sexo,
        };
    }

    public static OcorrenciaDoLoteDeNotas Conflito(
        Guid loteId, ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        ConferirArgumentosDoConflito(loteId, conflito, avaliacoes);
        ConferirAvaliacoesDoConflito(conflito, avaliacoes);
        return CriarConflito(loteId, conflito, avaliacoes);
    }

    internal static OcorrenciaDoLoteDeNotas ConflitoConferido(
        Guid loteId, ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        ConferirArgumentosDoConflito(loteId, conflito, avaliacoes);
        return CriarConflito(loteId, conflito, avaliacoes);
    }

    private static void ConferirArgumentosDoConflito(Guid loteId, ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(loteId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(conflito);
        ArgumentNullException.ThrowIfNull(avaliacoes);
        ArgumentOutOfRangeException.ThrowIfEqual(conflito.InscricaoId, Guid.Empty, nameof(conflito));
        ConferirLinhasEmConflito(conflito.NumerosDasLinhas);
    }

    private static OcorrenciaDoLoteDeNotas CriarConflito(Guid loteId, ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        OcorrenciaDoLoteDeNotas ocorrencia = new()
        {
            LoteId = loteId,
            Tipo = TipoDeOcorrenciaDoLote.Conflito,
            InscricaoId = conflito.InscricaoId,
            NumerosDasLinhas = [.. conflito.NumerosDasLinhas],
        };
        ocorrencia.RegistrarLinhasEmConflito(conflito.Linhas, avaliacoes);
        return ocorrencia;
    }

    private static void ConferirAvaliacoesDoConflito(
        ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        HashSet<(int NumeroDaLinha, Guid OfertaCursoId)> avaliadas = [];
        foreach (AvaliacaoDaLinhaEmConflito avaliacao in avaliacoes)
        {
            if (avaliacao.InscricaoId != conflito.InscricaoId ||
                !conflito.NumerosDasLinhas.Contains(avaliacao.NumeroDaLinha) ||
                !avaliadas.Add((avaliacao.NumeroDaLinha, avaliacao.OfertaCursoId)))
            {
                throw new ArgumentException("Cada avaliação deve pertencer ao conflito e ser única por linha e curso.", nameof(avaliacoes));
            }
        }
        ConferirCursosDasLinhasEmConflito(conflito, avaliacoes);
    }

    private static void ConferirCursosDasLinhasEmConflito(
        ConflitoDeLinhas conflito, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        int quantidadeDeCursos = avaliacoes.Select(avaliacao => avaliacao.OfertaCursoId).Distinct().Count();
        if (conflito.NumerosDasLinhas.Any(numero => avaliacoes.Count(avaliacao => avaliacao.NumeroDaLinha == numero) != quantidadeDeCursos))
        {
            throw new ArgumentException("Todas as linhas do conflito devem ser avaliadas nos mesmos cursos.", nameof(avaliacoes));
        }
    }

    private void RegistrarLinhasEmConflito(
        IReadOnlyList<ValueObjects.LinhaEmConflito> linhas, IReadOnlyList<AvaliacaoDaLinhaEmConflito> avaliacoes)
    {
        _linhasDoConflito.AddRange(linhas.Select(linha => LinhaDoConflitoDoRetorno.Criar(Id, linha)));
        foreach (AvaliacaoDaLinhaEmConflito avaliacao in avaliacoes)
        {
            _linhasDoConflito.Single(linha => linha.NumeroDaLinha == avaliacao.NumeroDaLinha).AcrescentarAvaliacao(avaliacao);
        }
    }

    private static void ConferirCpfMascarado(string cpfMascarado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cpfMascarado);
        if (!EstaMascarado(cpfMascarado))
        {
            throw new ArgumentException("O CPF da linha deve chegar mascarado (***.999.999-**).", nameof(cpfMascarado));
        }
    }

    private static void ConferirLinhasEmConflito(IReadOnlyList<int> numerosDasLinhas)
    {
        ArgumentNullException.ThrowIfNull(numerosDasLinhas);
        if (numerosDasLinhas.Count < 2)
        {
            throw new ArgumentException("Um conflito envolve ao menos duas linhas.", nameof(numerosDasLinhas));
        }
    }

    private static bool EstaMascarado(string cpf) =>
        cpf.Length == Cpf.TamanhoMascarado && cpf.StartsWith("***.", StringComparison.Ordinal) && cpf.EndsWith("-**", StringComparison.Ordinal);
}

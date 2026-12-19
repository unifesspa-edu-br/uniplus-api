namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinhaDoConflitoDoRetorno : IForensicEntity
{
    private readonly List<NotaDaLinhaDoConflito> _notas = [];
    private readonly List<AvaliacaoDoConflito> _avaliacoes = [];
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid OcorrenciaId { get; private init; }
    public int NumeroDaLinha { get; private init; }
    public string NumeroDeInscricaoNoEnem { get; private init; } = null!;
    public IReadOnlyCollection<NotaDaLinhaDoConflito> Notas => _notas.AsReadOnly();
    public IReadOnlyCollection<AvaliacaoDoConflito> Avaliacoes => _avaliacoes.AsReadOnly();
    private LinhaDoConflitoDoRetorno() { }

    public static LinhaDoConflitoDoRetorno Criar(Guid ocorrenciaId, LinhaEmConflito linha)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(ocorrenciaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(linha);
        ArgumentOutOfRangeException.ThrowIfLessThan(linha.NumeroDaLinha, 1, nameof(linha));
        ConferirNumero(linha.NumeroDeInscricaoNoEnem);
        ConferirAreas(linha.Areas);
        LinhaDoConflitoDoRetorno criada = new() { OcorrenciaId = ocorrenciaId, NumeroDaLinha = linha.NumeroDaLinha, NumeroDeInscricaoNoEnem = linha.NumeroDeInscricaoNoEnem };
        criada._notas.AddRange(linha.Areas.Select(area => NotaDaLinhaDoConflito.Criar(criada.Id, area)));
        return criada;
    }

    internal void AcrescentarAvaliacao(AvaliacaoDaLinhaEmConflito avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        if (avaliacao.NumeroDaLinha != NumeroDaLinha)
        {
            throw new ArgumentException("A avaliação deve pertencer à linha.", nameof(avaliacao));
        }
        if (_avaliacoes.Any(item => item.OfertaCursoId == avaliacao.OfertaCursoId))
        {
            throw new ArgumentException("A linha já tem avaliação neste curso.", nameof(avaliacao));
        }
        _avaliacoes.Add(AvaliacaoDoConflito.Criar(Id, OcorrenciaId, avaliacao));
    }

    private static void ConferirNumero(string numero)
    {
        ArgumentNullException.ThrowIfNull(numero);
        if (numero.Length != InscritoDoLoteDeNotas.DigitosDoNumeroDeInscricao || numero.Any(static c => c is < '0' or > '9'))
        {
            throw new ArgumentException("O número de inscrição no ENEM deve ter doze dígitos.", nameof(numero));
        }
    }

    private static void ConferirAreas(IReadOnlyList<ResultadoDaAreaNoRetorno> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count != AreaDoEnem.Todas.Count || areas.Select(static a => a.Area).Distinct().Count() != AreaDoEnem.Todas.Count)
        {
            throw new ArgumentException("A linha deve conter as cinco áreas sem repetição.", nameof(areas));
        }
    }
}

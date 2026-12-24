namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A definição, feita pela unidade que cuida das bancas, de quanto dura cada entrevista de uma análise. Cada mudança é um registro
/// novo, que nunca se altera: o de maior número é o que vale.
/// </summary>
public sealed class DefinicaoDaDuracaoDaEntrevista : IForensicEntity
{
    private DefinicaoDaDuracaoDaEntrevista() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A primeira banca que o edital declara para a análise, que a identifica.</summary>
    public Guid BancaId { get; private init; }

    /// <summary>A ordem da definição entre as da mesma análise, a partir de 1.</summary>
    public int Numero { get; private init; }

    public int Minutos { get; private init; }

    public string DefinidaPorEmissor { get; private init; } = null!;

    public string DefinidaPorContaId { get; private init; } = null!;

    /// <summary>O nome de quem definiu, no momento da definição.</summary>
    public string? DefinidaPorNome { get; private init; }

    public DateTimeOffset DefinidaEm { get; private init; }

    /// <summary>Confere a duração informada pela unidade, em minutos.</summary>
    /// <returns>A recusa quando a duração não foi informada ou é menor que um minuto.</returns>
    public static Result<int> ConferirMinutos(int? informados) => informados is >= 1
        ? Result<int>.Success(informados.Value)
        : Result<int>.ValidationFailure([new("duracaoEmMinutos", CadastroDaBancaErrors.DuracaoDaEntrevistaInvalida())]);

    /// <summary>Registra a duração, já conferida, que sucede a última da análise.</summary>
    /// <param name="processoSeletivoId">O processo seletivo a que a análise pertence.</param>
    /// <param name="primeiraBancaId">A primeira banca que o edital declara para a análise.</param>
    /// <param name="ultima">A última definição da análise; nula quando não há nenhuma.</param>
    /// <param name="minutos">A duração de cada entrevista, em minutos.</param>
    /// <param name="autora">Quem definiu.</param>
    /// <param name="instante">Quando definiu.</param>
    /// <exception cref="ArgumentException">
    /// Falta um identificador ou o instante, a duração é menor que um minuto ou já é a definida, ou a última definição é de outra análise.
    /// </exception>
    public static DefinicaoDaDuracaoDaEntrevista Registrar(
        Guid processoSeletivoId, Guid primeiraBancaId, DefinicaoDaDuracaoDaEntrevista? ultima, int minutos, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(primeiraBancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ConferirMudanca(ultima, primeiraBancaId, minutos);

        return new(ultima, minutos, autora)
        {
            Id = Guid.CreateVersion7(),
            ProcessoSeletivoId = processoSeletivoId,
            BancaId = primeiraBancaId,
            DefinidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DefinicaoDaDuracaoDaEntrevista(DefinicaoDaDuracaoDaEntrevista? ultima, int minutos, PessoaDaBanca autora)
    {
        Numero = (ultima?.Numero ?? 0) + 1;
        Minutos = minutos;
        DefinidaPorEmissor = autora.Emissor;
        DefinidaPorContaId = autora.ContaId;
        DefinidaPorNome = autora.Nome;
    }

    /// <summary>A revisão que esta definição fixa, a do <see cref="Numero"/>.</summary>
    public RevisaoDoRegistro ComoRevisao() => new(Numero);

    /// <summary>Se definir a duração dada muda a que está registrada.</summary>
    public bool MudaPara(int minutos) => minutos != Minutos;

    private static void ConferirMudanca(DefinicaoDaDuracaoDaEntrevista? ultima, Guid primeiraBancaId, int minutos)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minutos, 1);
        if (ultima is not null && ultima.BancaId != primeiraBancaId)
        {
            throw new ArgumentException("A última definição é de outra análise.", nameof(ultima));
        }

        if (ultima?.MudaPara(minutos) == false)
        {
            throw new ArgumentException("A duração dada já é a definida para a análise.", nameof(minutos));
        }
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A definição, feita pela unidade responsável pela fase, de como as pessoas de uma análise são distribuídas entre as bancas.
/// Cada mudança é um registro novo, que nunca se altera: o de maior número é o que vale.
/// </summary>
public sealed class DefinicaoDaFormaDeEncaminhamento : IForensicEntity
{
    private DefinicaoDaFormaDeEncaminhamento() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A primeira banca que o edital declara para a análise, que a identifica.</summary>
    public Guid BancaId { get; private init; }

    /// <summary>A ordem da definição entre as da mesma análise, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>A forma que a definição anterior fixou; nula na primeira.</summary>
    public FormaDeEncaminhamento? FormaAnterior { get; private init; }

    public FormaDeEncaminhamento Forma { get; private init; }

    public string DefinidaPorEmissor { get; private init; } = null!;

    public string DefinidaPorContaId { get; private init; } = null!;

    /// <summary>O nome de quem definiu, no momento da definição.</summary>
    public string? DefinidaPorNome { get; private init; }

    public DateTimeOffset DefinidaEm { get; private init; }

    /// <summary>Registra a definição que sucede a forma em vigor da análise.</summary>
    /// <exception cref="ArgumentException">Falta um identificador, o instante ou uma forma conhecida, ou a forma dada já é a definida.</exception>
    public static DefinicaoDaFormaDeEncaminhamento Registrar(
        Guid processoSeletivoId, Guid primeiraBancaId, FormaEmVigor emVigor, FormaDeEncaminhamento forma, PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(primeiraBancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ConferirMudanca(emVigor, forma);

        return new(emVigor, forma, autora)
        {
            Id = Guid.CreateVersion7(),
            ProcessoSeletivoId = processoSeletivoId,
            BancaId = primeiraBancaId,
            DefinidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DefinicaoDaFormaDeEncaminhamento(FormaEmVigor emVigor, FormaDeEncaminhamento forma, PessoaDaBanca autora)
    {
        Numero = emVigor.Revisao + 1;
        FormaAnterior = emVigor.Definida ? emVigor.Forma : null;
        Forma = forma;
        DefinidaPorEmissor = autora.Emissor;
        DefinidaPorContaId = autora.ContaId;
        DefinidaPorNome = autora.Nome;
    }

    /// <summary>A forma em vigor quando esta é a última definição da análise.</summary>
    public FormaEmVigor ComoFormaEmVigor() => new(Forma, Numero);

    private static void ConferirMudanca(FormaEmVigor emVigor, FormaDeEncaminhamento forma)
    {
        ArgumentNullException.ThrowIfNull(emVigor);
        if (!Enum.IsDefined(forma))
        {
            throw new ArgumentOutOfRangeException(nameof(forma), forma, "A forma de encaminhamento não existe.");
        }

        if (!emVigor.MudaPara(forma))
        {
            throw new ArgumentException("A forma dada já é a definida para a análise.", nameof(forma));
        }
    }
}

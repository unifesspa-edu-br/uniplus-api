namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A definição, feita pela unidade que cuida das bancas, dos parâmetros das entrevistas de uma análise. Cada mudança é um registro
/// novo, que nunca se altera: o de maior número é o que vale.
/// </summary>
public sealed class DefinicaoDosParametrosDaEntrevista : IForensicEntity
{
    private DefinicaoDosParametrosDaEntrevista() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A primeira banca que o edital declara para a análise, que a identifica.</summary>
    public Guid BancaId { get; private init; }

    /// <summary>A ordem da definição entre as da mesma análise, a partir de 1.</summary>
    public int Numero { get; private init; }

    public int DuracaoEmMinutos { get; private init; }

    public int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos { get; private init; }

    public int? ToleranciaDeAtrasoDaBancaEmMinutos { get; private init; }

    /// <summary>Em horas inteiras.</summary>
    public int? AntecedenciaMinimaDeAvisoEmHoras { get; private init; }

    public bool? DiscussaoGravada { get; private init; }

    public ParametrosDaEntrevista Parametros => ParametrosDaEntrevista.Gravados(
        DuracaoEmMinutos, ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, ToleranciaDeAtrasoDaBancaEmMinutos,
        AntecedenciaMinimaDeAvisoEmHoras, DiscussaoGravada);

    public string DefinidaPorEmissor { get; private init; } = null!;

    public string DefinidaPorContaId { get; private init; } = null!;

    /// <summary>O nome de quem definiu, no momento da definição.</summary>
    public string? DefinidaPorNome { get; private init; }

    public DateTimeOffset DefinidaEm { get; private init; }

    /// <summary>Registra os parâmetros que sucedem os últimos da análise.</summary>
    /// <param name="processoSeletivoId">O processo seletivo a que a análise pertence.</param>
    /// <param name="primeiraBancaId">A primeira banca que o edital declara para a análise.</param>
    /// <param name="ultima">A última definição da análise; nula quando não há nenhuma.</param>
    /// <param name="parametros">Os parâmetros, por inteiro: o que não vem neles deixa de valer.</param>
    /// <param name="autora">Quem definiu.</param>
    /// <param name="instante">Quando definiu.</param>
    /// <exception cref="ArgumentException">
    /// Falta um identificador ou o instante, os parâmetros já são os definidos, ou a última definição é de outra análise.
    /// </exception>
    public static DefinicaoDosParametrosDaEntrevista Registrar(
        Guid processoSeletivoId, Guid primeiraBancaId, DefinicaoDosParametrosDaEntrevista? ultima, ParametrosDaEntrevista parametros,
        PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(primeiraBancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(parametros);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ConferirMudanca(ultima, primeiraBancaId, parametros);

        return new(ultima, parametros, autora)
        {
            Id = Guid.CreateVersion7(),
            ProcessoSeletivoId = processoSeletivoId,
            BancaId = primeiraBancaId,
            DefinidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DefinicaoDosParametrosDaEntrevista(
        DefinicaoDosParametrosDaEntrevista? ultima, ParametrosDaEntrevista parametros, PessoaDaBanca autora)
    {
        Numero = (ultima?.Numero ?? 0) + 1;
        DuracaoEmMinutos = parametros.DuracaoEmMinutos;
        ToleranciaDeAtrasoDaPessoaCandidataEmMinutos = parametros.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos;
        ToleranciaDeAtrasoDaBancaEmMinutos = parametros.ToleranciaDeAtrasoDaBancaEmMinutos;
        AntecedenciaMinimaDeAvisoEmHoras = parametros.AntecedenciaMinimaDeAvisoEmHoras;
        DiscussaoGravada = parametros.DiscussaoGravada;
        DefinidaPorEmissor = autora.Emissor;
        DefinidaPorContaId = autora.ContaId;
        DefinidaPorNome = autora.Nome;
    }

    /// <summary>A revisão que esta definição fixa, a do <see cref="Numero"/>.</summary>
    public RevisaoDoRegistro ComoRevisao() => new(Numero);

    /// <summary>Se definir os parâmetros dados muda os que estão registrados.</summary>
    public bool MudaPara(ParametrosDaEntrevista parametros) => parametros != Parametros;

    private static void ConferirMudanca(
        DefinicaoDosParametrosDaEntrevista? ultima, Guid primeiraBancaId, ParametrosDaEntrevista parametros)
    {
        if (ultima is not null && ultima.BancaId != primeiraBancaId)
        {
            throw new ArgumentException("A última definição é de outra análise.", nameof(ultima));
        }

        if (ultima?.MudaPara(parametros) == false)
        {
            throw new ArgumentException("Os parâmetros dados já são os definidos para a análise.", nameof(parametros));
        }
    }
}

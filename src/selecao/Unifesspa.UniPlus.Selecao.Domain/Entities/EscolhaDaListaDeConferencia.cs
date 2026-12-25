namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A lista de conferência que a unidade escolheu para uma análise, com a cópia dos itens. Cada troca é um registro novo, que nunca
/// se altera: o de maior número é o que vale.
/// </summary>
public sealed class EscolhaDaListaDeConferencia : IForensicEntity
{
    public const int CodigoDaListaMaxLength = 60;

    public const int NomeDaListaMaxLength = 200;

    private readonly List<ItemDaEscolhaDaListaDeConferencia> _itens = [];

    private EscolhaDaListaDeConferencia() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A primeira banca que o edital declara para a análise, que a identifica.</summary>
    public Guid BancaId { get; private init; }

    /// <summary>A ordem da escolha entre as da mesma análise, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>A lista do cadastro que deu origem à cópia.</summary>
    public Guid ListaId { get; private init; }

    public string ListaCodigo { get; private init; } = null!;

    public string ListaNome { get; private init; } = null!;

    public string EscolhidaPorEmissor { get; private init; } = null!;

    public string EscolhidaPorContaId { get; private init; } = null!;

    /// <summary>O nome de quem escolheu, no momento da escolha.</summary>
    public string? EscolhidaPorNome { get; private init; }

    public DateTimeOffset EscolhidaEm { get; private init; }

    public IReadOnlyList<ItemDaEscolhaDaListaDeConferencia> Itens => [.. _itens.OrderBy(static item => item.Posicao)];

    /// <summary>Registra a escolha que sucede a anterior da mesma análise.</summary>
    /// <param name="processoSeletivoId">O processo da análise.</param>
    /// <param name="primeiraBancaId">A banca que identifica a análise.</param>
    /// <param name="anterior">A última escolha da análise, ou nulo quando esta é a primeira.</param>
    /// <param name="lista">A lista escolhida, como está no cadastro.</param>
    /// <param name="autora">A pessoa que escolheu.</param>
    /// <param name="instante">O instante da escolha.</param>
    /// <exception cref="ArgumentException">
    /// Falta um identificador ou o instante, a escolha anterior é de outra análise ou a lista dada já é a escolhida.
    /// </exception>
    public static EscolhaDaListaDeConferencia Registrar(
        Guid processoSeletivoId, Guid primeiraBancaId, EscolhaDaListaDeConferencia? anterior, ListaDeConferenciaCopiada lista,
        PessoaDaBanca autora, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(primeiraBancaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ConferirSucessao(processoSeletivoId, primeiraBancaId, anterior, lista);

        return new(Guid.CreateVersion7(), lista, autora)
        {
            ProcessoSeletivoId = processoSeletivoId,
            BancaId = primeiraBancaId,
            Numero = (anterior?.Numero ?? 0) + 1,
            EscolhidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private EscolhaDaListaDeConferencia(Guid id, ListaDeConferenciaCopiada lista, PessoaDaBanca autora)
    {
        ArgumentNullException.ThrowIfNull(autora);
        Id = id;
        ListaId = lista.Id;
        ListaCodigo = lista.Codigo;
        ListaNome = lista.Nome;
        EscolhidaPorEmissor = autora.Emissor;
        EscolhidaPorContaId = autora.ContaId;
        EscolhidaPorNome = autora.Nome;
        _itens.AddRange(lista.Itens.Select((item, indice) => ItemDaEscolhaDaListaDeConferencia.Copiar(id, indice + 1, item)));
    }

    /// <summary>A revisão que a próxima troca de lista precisa ter lido.</summary>
    public RevisaoDoRegistro ComoRevisao() => new(Numero);

    /// <summary>Se escolher a lista dada muda algo: é outra lista, ou os itens desta mudaram no cadastro.</summary>
    public bool MudaPara(ListaDeConferenciaCopiada lista)
    {
        ArgumentNullException.ThrowIfNull(lista);
        return lista.Id != ListaId || !Itens.Select(static item => item.ComoCopiado()).SequenceEqual(lista.Itens);
    }

    private static void ConferirSucessao(
        Guid processoSeletivoId, Guid primeiraBancaId, EscolhaDaListaDeConferencia? anterior, ListaDeConferenciaCopiada lista)
    {
        ArgumentNullException.ThrowIfNull(lista);
        ArgumentOutOfRangeException.ThrowIfEqual(lista.Id, Guid.Empty, nameof(lista));
        if (anterior is not null && (anterior.ProcessoSeletivoId != processoSeletivoId || anterior.BancaId != primeiraBancaId))
        {
            throw new ArgumentException("A escolha anterior é de outra análise.", nameof(anterior));
        }

        if (anterior?.MudaPara(lista) == false)
        {
            throw new ArgumentException("A lista dada já é a escolhida para a análise.", nameof(lista));
        }
    }
}

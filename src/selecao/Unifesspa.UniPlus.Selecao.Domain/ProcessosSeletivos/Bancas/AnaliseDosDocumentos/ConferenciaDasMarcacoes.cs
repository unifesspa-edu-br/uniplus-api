namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere as respostas da lista de conferência: primeiro cada marcação, na posição em que foi enviada, e depois, no registro final, os itens
/// sem resposta.
/// </summary>
/// <remarks>
/// O item que não existe e o que quem avalia não pode ver recebem a mesma recusa, para que ela não revele que o item existe
/// (UNI-REQ-0652).
/// </remarks>
internal static class ConferenciaDasMarcacoes
{
    private const string Lista = "marcacoes";

    internal static IReadOnlyList<FieldError> Conferir(IReadOnlyList<MarcacaoInformada> marcacoes, IReadOnlyList<string> chavesAplicaveis)
    {
        HashSet<string> respondidas = new(StringComparer.Ordinal);
        FieldError[] dasMarcacoes = [.. marcacoes.SelectMany(
            (marcacao, posicao) => DaMarcacao(marcacao, $"{Lista}[{posicao}]", respondidas, chavesAplicaveis))];

        return
        [
            .. DaLista(chavesAplicaveis),
            .. dasMarcacoes,
            .. chavesAplicaveis.Where(chave => !respondidas.Contains(chave)).Select(static chave =>
                new FieldError(Lista, ConferenciaDaBancaErrors.ItemSemMarcacao(), Identificadores: Identificar(chave))),
        ];
    }

    /// <summary>A resposta de cada item, na ordem da lista, das marcações que passaram por <see cref="Conferir"/>.</summary>
    internal static IReadOnlyList<MarcacaoConferida> Conferidas(
        IReadOnlyList<MarcacaoInformada> marcacoes, IReadOnlyList<string> chavesAplicaveis) =>
    [
        .. chavesAplicaveis.Select(chave =>
            new MarcacaoConferida(chave, marcacoes.Single(marcacao => marcacao.Chave == chave).RespostaReconhecida!.Value)),
    ];

    /// <summary>A conferência da gravação parcial: a lista pode vir incompleta, e a resposta nula desmarca.</summary>
    internal static IReadOnlyList<FieldError> ConferirMudancas(
        IReadOnlyList<MarcacaoInformada> mudancas, IReadOnlyList<string> chavesAplicaveis)
    {
        if (ForaDoTamanho(mudancas.Count) is { } recusa)
        {
            return [new FieldError(Lista, recusa)];
        }

        HashSet<string> respondidas = new(StringComparer.Ordinal);
        return
        [
            .. DaLista(chavesAplicaveis),
            .. mudancas.SelectMany((mudanca, posicao) => DaMudanca(mudanca, $"{Lista}[{posicao}]", respondidas, chavesAplicaveis)),
        ];
    }

    // Acima do limite não se confere uma a uma: a resposta levaria um erro por elemento enviado.
    private static DomainError? ForaDoTamanho(int quantas) => quantas switch
    {
        0 => ConferenciaDaBancaErrors.NenhumaMarcacaoInformada(),
        > ConteudoCifradoDasMarcacoes.MaximoDeRespostas => ConferenciaDaBancaErrors.ListaAcimaDoLimite(),
        _ => null,
    };

    private static FieldError[] DaMudanca(
        MarcacaoInformada mudanca, string campo, HashSet<string> respondidas, IReadOnlyList<string> chavesAplicaveis)
    {
        IReadOnlyList<IdentificadorDoItem>? identificadores = Identificar(mudanca.Chave);
        bool respostaDesconhecida = mudanca.Resposta is not null && mudanca.RespostaReconhecida is null;

        return
        [
            .. DaChave(mudanca.Chave, respondidas, chavesAplicaveis).Select(recusa => new FieldError($"{campo}.chave", recusa, Identificadores: identificadores)),
            .. respostaDesconhecida
                ? [new FieldError($"{campo}.resposta", ConferenciaDaBancaErrors.RespostaInvalida(), Identificadores: identificadores)]
                : Array.Empty<FieldError>(),
        ];
    }

    private static IEnumerable<FieldError> DaLista(IReadOnlyList<string> chavesAplicaveis) =>
        chavesAplicaveis.Count > ConteudoCifradoDasMarcacoes.MaximoDeRespostas
            ? [new FieldError(Lista, ConferenciaDaBancaErrors.ListaAcimaDoLimite())]
            : [];

    private static FieldError[] DaMarcacao(
        MarcacaoInformada marcacao, string campo, HashSet<string> respondidas, IReadOnlyList<string> chavesAplicaveis)
    {
        IReadOnlyList<IdentificadorDoItem>? identificadores = Identificar(marcacao.Chave);

        return
        [
            .. DaChave(marcacao.Chave, respondidas, chavesAplicaveis).Select(recusa => new FieldError($"{campo}.chave", recusa, Identificadores: identificadores)),
            .. DaResposta(marcacao).Select(recusa => new FieldError($"{campo}.resposta", recusa, Identificadores: identificadores)),
        ];
    }

    private static IReadOnlyList<DomainError> DaChave(string? chave, HashSet<string> respondidas, IReadOnlyList<string> chavesAplicaveis)
    {
        if (string.IsNullOrWhiteSpace(chave))
        {
            return [ConferenciaDaBancaErrors.ItemDeConferenciaNaoInformado()];
        }

        if (!chavesAplicaveis.Contains(chave, StringComparer.Ordinal))
        {
            return [ConferenciaDaBancaErrors.MarcacaoNaoSeAplica()];
        }

        return respondidas.Add(chave) ? [] : [ConferenciaDaBancaErrors.MarcacaoRepetida()];
    }

    private static IReadOnlyList<DomainError> DaResposta(MarcacaoInformada marcacao)
    {
        if (string.IsNullOrWhiteSpace(marcacao.Resposta))
        {
            return [ConferenciaDaBancaErrors.RespostaNaoInformada()];
        }

        return marcacao.RespostaReconhecida is null ? [ConferenciaDaBancaErrors.RespostaInvalida()] : [];
    }

    // O texto que não tem forma de chave não volta na resposta: pode ser qualquer coisa digitada, inclusive dado pessoal.
    private static IReadOnlyList<IdentificadorDoItem>? Identificar(string? chave) =>
        ChaveLocal.Criar(chave).IsSuccess ? [new(Lista, chave!)] : null;
}

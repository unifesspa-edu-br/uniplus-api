namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A chave da lista que a leitura recusou, pela posição em que veio (a partir de 0), e o erro.</summary>
internal sealed record RecusaDaChaveDaLista(int Indice, DomainError Erro);

/// <summary>As chaves da lista que a leitura manteve, na ordem em que vieram, e as que recusou.</summary>
internal sealed record ChavesDaListaLidas(IReadOnlyList<ChaveLocal> Validas, IReadOnlyList<RecusaDaChaveDaLista> Recusas)
{
    internal static ChavesDaListaLidas Nenhuma { get; } = new([], []);
}

/// <summary>
/// Lê as chaves declaradas da lista das bancas que publicam. A chave de forma inválida ou repetida é recusada sozinha: sai da lista, e
/// as demais seguem para a conferência. Lista omitida e lista vazia valem o mesmo.
/// </summary>
internal static class LeituraDasChavesDasBancasQuePublicam
{
    internal static ChavesDaListaLidas Ler(IReadOnlyList<string?>? declaradas)
    {
        if (declaradas is null || declaradas.Count == 0)
        {
            return ChavesDaListaLidas.Nenhuma;
        }

        HashSet<string> vistas = new(StringComparer.Ordinal);
        (int Indice, ChaveLocal Chave, DomainError? Erro)[] lidas = [.. declaradas.Select((texto, indice) => Ler(texto, indice, vistas))];

        return new ChavesDaListaLidas(
            [.. lidas.Where(static lida => lida.Erro is null).Select(static lida => lida.Chave)],
            [.. lidas.Where(static lida => lida.Erro is not null).Select(static lida => new RecusaDaChaveDaLista(lida.Indice, lida.Erro!))]);
    }

    private static (int Indice, ChaveLocal Chave, DomainError? Erro) Ler(string? texto, int indice, HashSet<string> vistas)
    {
        Result<ChaveLocal> chave = ChaveLocal.Criar(texto);
        if (chave.IsFailure)
        {
            return (indice, default, new DomainError(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, chave.Error!.Message));
        }

        return (indice, chave.Value, vistas.Add(chave.Value.Valor) ? null : Repetida);
    }

    private static DomainError Repetida { get; } = new(
        DocumentoDaConfiguracaoErrorCodes.ChaveRepetida, "A banca já consta antes na lista; cada banca só pode aparecer uma vez.");
}

namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um item de conferência como a declaração o traz, antes da conferência; a chave e o texto seguem como foram escritos.</summary>
/// <param name="Chave">A chave do item na banca.</param>
/// <param name="Texto">O texto do item.</param>
public sealed record ItemDeConferenciaDeclarado(string? Chave, string? Texto, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Condicoes = null);

/// <summary>Confere os itens de conferência declarados pela banca.</summary>
public static class ItensDeConferenciaDaBanca
{
    /// <summary>Limita o conteúdo cifrado das respostas de um parecer, que cabe num só registro.</summary>
    public const int MaximoDeItens = 200;

    /// <summary>Resolve os itens na ordem declarada ou devolve as recusas de forma.</summary>
    public static Result<IReadOnlyList<ItemDeConferencia>> Resolver(IReadOnlyList<ItemDeConferenciaDeclarado> declarados, string campoDaBanca)
    {
        ArgumentNullException.ThrowIfNull(declarados);
        HashSet<string> vistas = new(StringComparer.Ordinal);
        FieldError[] recusasDaForma = [.. declarados.SelectMany((item, posicao) => DaForma(item, $"{campoDaBanca}.itensDeConferencia[{posicao}]", vistas))];
        (PredicadoDnf? Valor, IReadOnlyList<FieldError> Recusas)[] condicoes = [.. declarados.Select((item, posicao) =>
            LeituraDasCondicoesDoItem.Ler(item.Condicoes, $"{campoDaBanca}.itensDeConferencia[{posicao}].condicoes"))];
        FieldError[] recusas =
            [.. DaQuantidade(declarados.Count, campoDaBanca), .. recusasDaForma, .. condicoes.SelectMany(static condicao => condicao.Recusas)];
        return recusas.Length > 0
            ? Result<IReadOnlyList<ItemDeConferencia>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<ItemDeConferencia>>.Success([.. declarados.Select((item, posicao) =>
                ItemDeConferencia.Criar(ChaveLocal.Criar(item.Chave).Value, item.Texto!, posicao + 1, condicoes[posicao].Valor))]);
    }

    private static IEnumerable<FieldError> DaQuantidade(int quantidade, string campoDaBanca) =>
        quantidade <= MaximoDeItens
            ? []
            : [new FieldError($"{campoDaBanca}.itensDeConferencia", new DomainError(
                DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite, $"A lista de conferência tem até {MaximoDeItens} itens."))];

    private static IEnumerable<FieldError> DaForma(ItemDeConferenciaDeclarado item, string campo, HashSet<string> vistas) =>
        [.. DaChave(item.Chave, campo, vistas), .. DoTexto(item.Texto, campo)];

    private static IEnumerable<FieldError> DaChave(string? texto, string campo, HashSet<string> vistas)
    {
        Result<ChaveLocal> chave = ChaveLocal.Criar(texto);
        if (chave.IsFailure)
        {
            return [new FieldError($"{campo}.chave", new DomainError(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, chave.Error!.Message))];
        }

        return vistas.Add(chave.Value.Valor)
            ? []
            : [new FieldError($"{campo}.chave", new DomainError(
                DocumentoDaConfiguracaoErrorCodes.ChaveRepetida, "Este item de conferência já aparece na lista da banca. Mantenha-o apenas uma vez."))];
    }

    private static IEnumerable<FieldError> DoTexto(string? texto, string campo)
    {
        if (!TextoDoItemDeConferencia.Informado(texto))
        {
            return [new FieldError($"{campo}.texto", new DomainError(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, "Informe o texto do item de conferência."))];
        }

        return TextoDoItemDeConferencia.DentroDoLimite(texto!)
            ? []
            : [new FieldError($"{campo}.texto", new DomainError(
                DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite, $"O texto do item de conferência tem até {ItemDeConferencia.TextoMaxLength} caracteres."))];
    }
}

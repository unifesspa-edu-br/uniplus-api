namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um item de conferência como a declaração o traz, antes da conferência; a chave e o texto seguem como foram escritos.</summary>
/// <param name="Chave">A chave do item na banca.</param>
/// <param name="Texto">O texto do item.</param>
/// <param name="ModalidadesDaConvocacao">Os códigos das modalidades a que o item se aplica; nula quando o item não declara o filtro.</param>
public sealed record ItemDeConferenciaDeclarado(string? Chave, string? Texto, IReadOnlyList<string>? ModalidadesDaConvocacao = null);

/// <summary>
/// Os itens de conferência de uma banca: confere a forma de cada item (chave, repetição e texto) e as modalidades dele, recusa
/// tudo junto, e mantém a linha de mesma chave quando a declaração substitui a lista. O domínio não consulta o cadastro: quem chama
/// traz a busca já resolvida.
/// </summary>
public static class ItensDeConferenciaDaBanca
{
    /// <summary>
    /// Os itens declarados, na ordem, ou as recusas: primeiro as da forma de cada item, na posição dele, e depois as das modalidades
    /// de cada item. O item recusado fica de fora, e as demais conferências dele seguem.
    /// </summary>
    /// <param name="declarados">Os itens como foram declarados.</param>
    /// <param name="buscar">A cópia do cadastro vivo para o código da modalidade, ou nula quando o cadastro não a tem.</param>
    /// <param name="campoDaBanca">O campo da banca na declaração, sem o nome da lista.</param>
    /// <param name="citacao">Como as mensagens citam a banca.</param>
    public static Result<IReadOnlyList<ItemDeConferencia>> Resolver(
        IReadOnlyList<ItemDeConferenciaDeclarado> declarados, Func<string, ModalidadeDaConvocacaoCopiada?> buscar, string campoDaBanca, string citacao)
    {
        ArgumentNullException.ThrowIfNull(declarados);
        ArgumentNullException.ThrowIfNull(buscar);

        HashSet<string> vistas = new(StringComparer.Ordinal);
        Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>?[] modalidades = [.. declarados.Select((item, posicao) => item.ModalidadesDaConvocacao is null
            ? null
            : ModalidadesDaBanca.Resolver(item.ModalidadesDaConvocacao, buscar, $"{campoDaBanca}.itensDeConferencia[{posicao}]", citacao))];
        FieldError[] recusas = [.. declarados.SelectMany((item, posicao) => DaForma(item, $"{campoDaBanca}.itensDeConferencia[{posicao}]", vistas)),
            .. modalidades.SelectMany(static resolvidas => resolvidas?.Errors ?? [])];

        return recusas.Length > 0
            ? Result<IReadOnlyList<ItemDeConferencia>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<ItemDeConferencia>>.Success([.. declarados.Select((item, posicao) =>
                ItemDeConferencia.Criar(ChaveLocal.Criar(item.Chave).Value, item.Texto!, posicao + 1, modalidades[posicao]?.Value))]);
    }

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
        if (string.IsNullOrWhiteSpace(texto))
        {
            return [new FieldError($"{campo}.texto", new DomainError(DocumentoDaConfiguracaoErrorCodes.ValorInvalido, "Informe o texto do item de conferência."))];
        }

        return texto.Length <= ItemDeConferencia.TextoMaxLength
            ? []
            : [new FieldError($"{campo}.texto", new DomainError(
                DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite, $"O texto do item de conferência tem até {ItemDeConferencia.TextoMaxLength} caracteres."))];
    }
}

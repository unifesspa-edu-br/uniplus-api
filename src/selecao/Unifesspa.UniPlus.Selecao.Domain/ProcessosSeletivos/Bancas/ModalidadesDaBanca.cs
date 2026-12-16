namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As modalidades da convocação que uma banca declara: resolve cada código no cadastro, recusa o desconhecido e o repetido na
/// mesma lista e mantém a lista que a banca já guarda quando a declaração a substitui. O domínio não consulta o cadastro: quem
/// chama traz a busca já resolvida.
/// </summary>
public static class ModalidadesDaBanca
{
    private const int LimiteDaCitacao = 59;

    /// <summary>
    /// As cópias dos códigos declarados, na ordem declarada, ou as recusas: primeiro cada código desconhecido, na posição dele, e
    /// depois cada repetição, na posição dela. O código repetido e conhecido não impede as demais comparações.
    /// </summary>
    /// <param name="codigos">Os códigos declarados.</param>
    /// <param name="buscar">A cópia do cadastro vivo para o código, ou nula quando o cadastro não a tem.</param>
    /// <param name="campoDaBanca">O campo da banca na declaração, sem o nome da lista.</param>
    /// <param name="citacao">Como as mensagens citam a banca.</param>
    public static Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>> Resolver(
        IReadOnlyList<string>? codigos, Func<string, ModalidadeDaConvocacaoCopiada?> buscar, string campoDaBanca, string citacao)
    {
        ArgumentNullException.ThrowIfNull(buscar);
        if (codigos is null or { Count: 0 })
        {
            return Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>.ValidationFailure([Obrigatoria(campoDaBanca)]);
        }

        ModalidadeDaConvocacaoCopiada?[] copias = [.. codigos.Select(buscar)];
        FieldError[] recusas = [.. Desconhecidas(codigos, copias, campoDaBanca, citacao), .. Repetidas(codigos, campoDaBanca, citacao)];

        return recusas.Length > 0
            ? Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>.Success([.. copias.Select(static copia => copia!)]);
    }

    internal static FieldError Obrigatoria(string campoDaBanca) => new(
        $"{campoDaBanca}.modalidadesDaConvocacao", new DomainError(BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria,
            "A banca precisa declarar ao menos uma modalidade da convocação que atende."));

    internal static string Citada(string valor) => CaracteresInvisiveis.ParaEco(valor, LimiteDaCitacao);

    private static IEnumerable<FieldError> Desconhecidas(
        IReadOnlyList<string> codigos, ModalidadeDaConvocacaoCopiada?[] copias, string campoDaBanca, string citacao) =>
        codigos
            .Select(static (codigo, posicao) => (codigo, posicao))
            .Where(par => copias[par.posicao] is null)
            .Select(par => new FieldError($"{campoDaBanca}.modalidadesDaConvocacao[{par.posicao}]", new DomainError(
                BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida,
                $"A banca '{citacao}' declara a modalidade da convocação '{Citada(par.codigo)}', que não existe ou está desativada no cadastro. Selecione uma modalidade ativa no cadastro.")));

    private static FieldError[] Repetidas(IReadOnlyList<string> codigos, string campoDaBanca, string citacao)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);

        return [.. codigos
            .Select(static (codigo, posicao) => (codigo, posicao))
            .Where(par => !vistos.Add(par.codigo))
            .Select(par => new FieldError($"{campoDaBanca}.modalidadesDaConvocacao[{par.posicao}]", new DomainError(
                BancaErrorCodes.ModalidadeDaConvocacaoRepetida,
                $"A banca '{citacao}' declara a modalidade da convocação '{Citada(par.codigo)}' mais de uma vez. Declare cada modalidade uma única vez nesta lista.")))];
    }
}

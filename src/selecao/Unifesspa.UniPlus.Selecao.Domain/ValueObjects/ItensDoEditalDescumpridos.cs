namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Os itens do edital que a banca aponta como descumpridos, como «3.8» ou «9.2.1», na ordem em que foram informados e sem limite de
/// quantidade. Pode não haver nenhum. É a conferência única dos itens, em qualquer parecer.
/// </summary>
public sealed class ItensDoEditalDescumpridos
{
    public const int TamanhoMaximoDoItem = 20;

    private ItensDoEditalDescumpridos(IReadOnlyList<string> itens) => Itens = itens;

    /// <summary>Os itens sem espaço nas pontas e em NFC.</summary>
    public IReadOnlyList<string> Itens { get; }

    /// <param name="informados">Os itens como foram digitados; nula ou vazia quando não há nenhum.</param>
    /// <param name="campo">O campo do pedido que traz a lista; a recusa aponta a posição do item nele.</param>
    /// <returns>
    /// Os itens, ou juntas as recusas de cada posição: item vazio, longo demais, com caractere não aceito ou igual a um anterior, sem
    /// diferenciar acento nem maiúscula. A recusa não repete o que foi digitado.
    /// </returns>
    public static Result<ItensDoEditalDescumpridos> Criar(IReadOnlyList<string?>? informados, string campo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(campo);
        string?[] digitados = [.. informados ?? []];
        string[] itens = [.. digitados.Select(static item => TextoNormalizavel.AparadoEmNfc(item ?? string.Empty))];
        HashSet<string> vistos = new(StringComparer.Ordinal);
        FieldError[] recusas = [.. itens.SelectMany((item, i) =>
            DoItem(digitados[i] ?? string.Empty, item, i + 1, vistos).Select(recusa => new FieldError($"{campo}[{i}]", recusa)))];
        return recusas.Length > 0
            ? Result<ItensDoEditalDescumpridos>.ValidationFailure(recusas)
            : Result<ItensDoEditalDescumpridos>.Success(new(Array.AsReadOnly(itens)));
    }

    public override string ToString() => nameof(ItensDoEditalDescumpridos);

    private static List<DomainError> DoItem(string digitado, string item, int posicao, HashSet<string> vistos)
    {
        if (item.Length == 0)
            return [ParecerDaBancaErrors.ItemDoEditalNaoInformado(posicao)];
        bool normalizavel = TextoNormalizavel.TentarNormalizar(item, out _);
        List<DomainError> recusas = [];
        if (item.Length > TamanhoMaximoDoItem)
            recusas.Add(ParecerDaBancaErrors.ItemDoEditalAcimaDoLimite(posicao));
        if (!normalizavel || TemCaractereRecusado(digitado, item))
            recusas.Add(ParecerDaBancaErrors.ItemDoEditalComCaractereNaoAceito(posicao));
        if (normalizavel && !vistos.Add(FormaParaComparacao.De(item)))
            recusas.Add(ParecerDaBancaErrors.ItemDoEditalRepetido(posicao));
        return recusas;
    }

    // O texto como veio: aparar tiraria das pontas o caractere de controle que o .NET trata como espaço. O aparado fica numa linha só.
    private static bool TemCaractereRecusado(string digitado, string aparado) =>
        TextoNormalizavel.TemCaractereRecusadoEmVariasLinhas(digitado) || CaracteresInvisiveis.Contem(aparado);
}

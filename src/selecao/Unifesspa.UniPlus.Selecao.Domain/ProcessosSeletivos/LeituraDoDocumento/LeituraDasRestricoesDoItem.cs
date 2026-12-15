namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Lê as restrições de valor do item pela fábrica do domínio, na ordem enviada, e acumula as recusas de cada uma. O limite chega como
/// o texto do documento e é convertido sem perder o número: o presente que não cabe num decimal, ou que perderia dígitos nele, é recusado no campo dele, e o ausente é
/// sem limite. Com limite ilegível, a fábrica ainda é ouvida e as causas independentes dos limites se somam; nas restrições que usam os limites, a conclusão dela sobre eles é descartada, porque só diria que o limite ilegível falta. A condição das opções que vem como lista vazia é recusada no campo dela, porque a lista vazia não vale sempre. A
/// restrição recusada fica nula; a fábrica só se ouve com os limites lidos, porque a conclusão dela depende deles; as demais continuam lidas.
/// </summary>
internal static class LeituraDasRestricoesDoItem
{
    private static readonly DomainError LimiteInvalido = new(
        RestricaoValorErrorCodes.LimitesIncoerentes, "O limite da restrição precisa ser um número que cabe no campo.");

    internal static (IReadOnlyList<RestricaoValor?> Restricoes, IReadOnlyList<FieldError> Recusas) Ler(IReadOnlyList<RestricaoDeValorNoDocumento> restricoes)
    {
        (RestricaoValor? Restricao, FieldError[] Recusas)[] lidas = [.. restricoes.Select(static (restricao, posicao) => Ler(restricao, posicao))];

        return ([.. lidas.Select(static lida => lida.Restricao)], [.. lidas.SelectMany(static lida => lida.Recusas)]);
    }

    private static (RestricaoValor? Restricao, FieldError[] Recusas) Ler(RestricaoDeValorNoDocumento restricao, int posicao)
    {
        (decimal? minimo, FieldError[] doMinimo) = Limite(restricao.Minimo, "minimo");
        (decimal? maximo, FieldError[] doMaximo) = Limite(restricao.Maximo, "maximo");
        FieldError[] doLimite = [.. doMinimo, .. doMaximo];
        Result<RestricaoValor> lida = EntradaDeRegras.Restricao(EntradasDoItemNoDocumento.Restricao(restricao, minimo, maximo));
        FieldError[] recusas = [.. doLimite, .. EntradasSemAlternativa(restricao), .. RecusasDaFabrica(restricao, lida, doLimite.Length > 0)];

        return (recusas.Length == 0 && lida.IsSuccess ? lida.Value : null, [.. recusas.Select(recusa => recusa.NoCaminhoDoItem($"restricoes[{posicao}]"))]);
    }

    private static IEnumerable<FieldError> RecusasDaFabrica(RestricaoDeValorNoDocumento restricao, Result<RestricaoValor> lida, bool limiteIlegivel) =>
        limiteIlegivel && UsaOsLimites(restricao.Tipo) ? [] : NomesNoDocumento.DoDocumento(lida.Errors);

    private static bool UsaOsLimites(string? tipo) =>
        RestricoesDeValor.TipoDeclarado(tipo) is TipoRestricaoValor.FaixaNumerica or TipoRestricaoValor.TamanhoTexto;

    private static (decimal? Valor, FieldError[] Recusas) Limite(string? texto, string campo) =>
        texto is null
            ? (null, [])
            : NumeroDoDocumento.TentarDecimal(texto, out decimal valor)
                ? (valor, [])
                : (null, [new FieldError(campo, LimiteInvalido)]);

    private static IEnumerable<FieldError> EntradasSemAlternativa(RestricaoDeValorNoDocumento restricao) =>
        restricao.Entradas
            .Select(static (entrada, posicao) => (entrada, posicao))
            .Where(static par => par.entrada.Quando is { Count: 0 })
            .Select(static par => new FieldError($"entradas[{par.posicao}].quando", LeituraDasCondicoesDoItem.AlternativasVazias));
}

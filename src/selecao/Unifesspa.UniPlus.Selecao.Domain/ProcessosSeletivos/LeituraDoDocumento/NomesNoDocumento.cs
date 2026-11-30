namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O campo de uma recusa de fábrica do domínio com o nome que o documento dá a ele: o item não tem <c>apresentacao</c> nem
/// <c>regras</c>, o dado se chama <c>codigoDoDado</c>, as ocorrências do grupo são campos do próprio grupo e a condição da obrigatoriedade
/// se chama <c>quando</c>. A leitura nomeia o campo aqui, e o ponteiro do documento sai das partes recusadas sem outra tradução.
/// </summary>
internal static class NomesNoDocumento
{
    private static readonly (string Do, string Para)[] Trechos =
    [
        ("apresentacao.", string.Empty),
        ("regras.", string.Empty),
        ("ocorrencias.", string.Empty),
        ("obrigatoriedade.predicado", "obrigatoriedade.quando"),
    ];

    private const string CampoDoDadoNoDominio = "dadoCodigo";
    private const string CampoDaCondicaoNoDominio = ".dado";
    private const string CampoDoDado = "codigoDoDado";

    /// <summary>A recusa com o campo no nome do documento; a que não tem campo continua sem campo.</summary>
    internal static FieldError DoDocumento(FieldError recusa) =>
        recusa.Field is { } campo ? recusa with { Field = Renomeado(campo) } : recusa;

    internal static IEnumerable<FieldError> DoDocumento(IEnumerable<FieldError> recusas) => recusas.Select(DoDocumento);

    private static string Renomeado(string campo)
    {
        string nome = campo == CampoDoDadoNoDominio ? CampoDoDado : campo;
        foreach ((string trecho, string novo) in Trechos)
        {
            nome = nome.Replace(trecho, novo, StringComparison.Ordinal);
        }

        return nome.EndsWith(CampoDaCondicaoNoDominio, StringComparison.Ordinal)
            ? string.Concat(nome.AsSpan(0, nome.Length - CampoDaCondicaoNoDominio.Length), ".", CampoDoDado)
            : nome;
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Regras.Entradas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Os dados do candidato e as versões de termo que a coleta cita, sem repetição e na ordem em que aparecem.</summary>
/// <param name="DadosDoCandidato">Os códigos dos dados do candidato.</param>
/// <param name="VersoesDeTermo">Os pares de código do termo e número da versão.</param>
internal sealed record CodigosDaColetaCitados(
    IReadOnlyList<string> DadosDoCandidato,
    IReadOnlyList<(string Codigo, int Numero)> VersoesDeTermo);

/// <summary>
/// Reúne o que os formulários e os cálculos do documento citam do catálogo de dados do candidato e do catálogo de termos: o código do
/// dado dos itens, dos subitens dos grupos e dos cálculos, os dados citados pelas condições de exibição, de obrigatoriedade, de
/// impedimento, das regras de cálculo e dos conjuntos de valores, e cada termo pelo código e pelo número da versão. O número da
/// versão chega como texto: o que não é inteiro não é citado aqui, e a recusa dele é do domínio. Não confere o que cada código é.
/// </summary>
internal static class CodigosCitadosNaColeta
{
    internal static CodigosDaColetaCitados Em(DeclaracoesDoDocumento declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);

        return new(
            CodigosDistintos.De([.. declaracoes.OpcoesDosDados.Select(static dado => dado.DadoCodigo), .. declaracoes.Formularios.SelectMany(static formulario => DadosDoFormulario(formulario)), .. declaracoes.CalculosDosDados.SelectMany(static calculo => DadosDoCalculo(calculo))]),
            VersoesDeTermoDos(declaracoes.Formularios));
    }

    private static IEnumerable<string?> DadosDoFormulario(FormularioNoDocumento formulario) =>
    [
        .. formulario.Paginas.SelectMany(static pagina => DasCondicoes(pagina.Exibicao)),
        .. formulario.Itens.SelectMany(static item => DadosDoItem(item)),
        .. formulario.Grupos.SelectMany(static grupo => DadosDoGrupo(grupo)),
        .. formulario.Termos.SelectMany(static termo => DadosDoTermo(termo)),
    ];

    private static IEnumerable<string?> DadosDoItem(ItemNoDocumento item) =>
    [
        item.CodigoDoDado,
        .. DasCondicoes(item.Exibicao),
        .. DasCondicoes(item.Obrigatoriedade?.Quando),
        .. DasCondicoes(item.Impedimento?.Quando),
        .. item.Restricoes.SelectMany(static restricao => DadosDaRestricao(restricao)),
    ];

    private static IEnumerable<string?> DadosDaRestricao(RestricaoDeValorNoDocumento restricao) =>
    [
        .. restricao.CodigosDosDados,
        .. restricao.Entradas.SelectMany(static entrada => DasCondicoes(entrada.Quando)),
    ];

    private static IEnumerable<string?> DadosDoGrupo(GrupoNoDocumento grupo) =>
    [
        .. DasCondicoes(grupo.Exibicao),
        .. DasCondicoes(grupo.Obrigatoriedade?.Quando),
        .. grupo.Subitens.SelectMany(static subitem => DadosDoItem(subitem)),
    ];

    private static IEnumerable<string?> DadosDoTermo(TermoNoDocumento termo) =>
    [
        .. DasCondicoes(termo.Exibicao),
        .. DasCondicoes(termo.Obrigatoriedade?.Quando),
    ];

    private static IEnumerable<string?> DadosDoCalculo(CalculoNoDocumento calculo) =>
    [
        calculo.CodigoDoDado,
        .. calculo.Regras.SelectMany(static regra => DasCondicoes(regra.Quando)),
    ];

    internal static IEnumerable<string?> DasCondicoes(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas) =>
        (alternativas ?? []).SelectMany(static alternativa => alternativa).Select(static condicao => condicao.CodigoDoDado);

    private static IReadOnlyList<(string Codigo, int Numero)> VersoesDeTermoDos(IReadOnlyList<FormularioNoDocumento> formularios) =>
    [
        .. formularios
            .SelectMany(static formulario => formulario.Termos)
            .Select(static termo => (termo.TermoCodigo, Numero: NumeroDaVersao(termo.VersaoNumero)))
            .Where(static versao => versao.TermoCodigo is not null && versao.Numero is not null)
            .Select(static versao => (versao.TermoCodigo!, versao.Numero!.Value))
            .Distinct(),
    ];

    private static int? NumeroDaVersao(string? texto) =>
        texto is not null && NumeroDoDocumento.TentarInteiro(texto, out int numero) ? numero : null;
}

namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A montagem das definições, das entradas e das condições que os testes da avaliação do formulário
/// repetem: uma página de dados, com os itens e as respostas dadas.
/// </summary>
internal static class ApoioDaAvaliacaoDoFormulario
{
    internal const string Pagina = "DADOS";

    internal static DefinicaoFormulario Formulario(params DefinicaoItem[] itens) =>
        new([new DefinicaoPagina(Pagina, exibicao: null, itens)], termos: [], derivacoes: []);

    internal static DefinicaoItem Item(
        string dado,
        PredicadoDnf? exibicao = null,
        Obrigatoriedade? obrigatoriedade = null,
        IReadOnlyList<RestricaoValor>? restricoes = null) =>
        new(dado, exibicao, obrigatoriedade ?? Obrigatoriedade.Sempre, restricoes ?? []);

    internal static EntradaAvaliacaoFormulario Entrada(bool paginaConcluida, params (string Dado, object Valor)[] respostas) =>
        new(
            Respostas(respostas),
            paginaConcluida ? new HashSet<string>([Pagina], StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
            Envio: null);

    internal static Dictionary<string, JsonElement> Respostas((string Dado, object Valor)[] respostas) =>
        respostas.ToDictionary(
            static r => r.Dado,
            static r => r.Valor is JsonElement json ? json : JsonSerializer.SerializeToElement(r.Valor),
            StringComparer.Ordinal);

    internal static CondicaoDnf Condicao(string dado, Operador operador, object valor) =>
        CondicaoDnf.Criar(
            dado,
            operador,
            valor is JsonElement json ? json : JsonSerializer.SerializeToElement(valor)).Value!;

    internal static PredicadoDnf Predicado(params CondicaoDnf[] condicoes) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. condicoes.Select(static c => (0, c))]).Value!;

    internal static DerivacaoDoDado Derivacao(string dado, PredicadoDnf quando, string contribui)
    {
        RegraDerivacao regra = RegraDerivacao.Criar(quando, contribui).Value!;
        return DerivacaoDoDado.Criar(dado, [regra], regra.DadosCitados, [contribui]).Value!;
    }
}

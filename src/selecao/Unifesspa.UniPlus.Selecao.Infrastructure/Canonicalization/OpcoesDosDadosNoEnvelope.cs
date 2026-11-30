namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class OpcoesDosDadosNoEnvelope
{
    internal static JsonArray Serializar(IReadOnlyList<OpcoesDoDado> dados) => new([.. dados
        .OrderBy(static dado => dado.DadoCodigo, StringComparer.Ordinal).Select(static dado => (JsonNode)new JsonObject
        {
            ["dadoCodigo"] = dado.DadoCodigo,
            ["opcoes"] = new JsonArray([.. dado.Opcoes.OrderBy(static opcao => opcao.Ordem).Select(static opcao => (JsonNode)new JsonObject
                { ["codigo"] = opcao.Codigo, ["rotulo"] = opcao.Rotulo })]),
            ["quantidadeMinimaDeEscolhas"] = dado.DadoCodigo == EdicoesDoEnem.Fato ? 1 : dado.QuantidadeMinimaDeEscolhas,
            ["quantidadeMaximaDeEscolhas"] = dado.QuantidadeMaximaDeEscolhas,
        })]);

    internal static IReadOnlyList<OpcoesDoDado> Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonArray dados = leitor.Array(payload, "opcoesDosDados", "$");
        return leitor.Falhou ? [] : LeituraDeItens.Ler(leitor, dados, "$.opcoesDosDados", LerDado) ?? [];
    }

    private static OpcoesDoDado LerDado(LeitorEnvelope leitor, JsonObject dado, string caminho)
    {
        leitor.ExigirChaves(dado, caminho, "dadoCodigo", "opcoes", "quantidadeMinimaDeEscolhas", "quantidadeMaximaDeEscolhas");
        string codigo = leitor.TextoNaoVazio(dado, "dadoCodigo", caminho);
        int? minima = leitor.InteiroOpcional(dado, "quantidadeMinimaDeEscolhas", caminho);
        int? maxima = leitor.InteiroOpcional(dado, "quantidadeMaximaDeEscolhas", caminho);
        JsonArray opcoes = leitor.Array(dado, "opcoes", caminho);
        return new(codigo, leitor.Falhou ? [] : LerOpcoes(leitor, codigo, opcoes, caminho), minima, maxima);
    }

    private static List<OpcaoDeclaradaFato> LerOpcoes(LeitorEnvelope leitor, string codigo, JsonArray opcoes, string caminho)
    {
        List<OpcaoDeclaradaFato> lidas = [];
        for (int indice = 0; indice < opcoes.Count && !leitor.Falhou; indice++)
        {
            OpcaoDeclaradaFato? opcao = LerOpcao(leitor, codigo, opcoes, caminho, indice);
            if (opcao is not null) { lidas.Add(opcao); }
        }
        return lidas;
    }

    private static OpcaoDeclaradaFato? LerOpcao(LeitorEnvelope leitor, string codigo, JsonArray opcoes, string caminho, int indice)
    {
        JsonObject opcao = leitor.ItemObjeto(opcoes, indice, $"{caminho}.opcoes");
        string local = $"{caminho}.opcoes[{indice}]";
        if (leitor.Falhou) { return null; }
        leitor.ExigirChaves(opcao, local, "codigo", "rotulo");
        string valor = leitor.Texto(opcao, "codigo", local);
        string rotulo = leitor.Texto(opcao, "rotulo", local);
        if (leitor.Falhou) { return null; }
        Result<OpcaoDeclaradaFato> criada = OpcaoDeclaradaFato.Criar(codigo, valor, rotulo, indice);
        return criada.IsSuccess ? criada.Value : leitor.Malformado<OpcaoDeclaradaFato>(local, "opção inválida.");
    }
}

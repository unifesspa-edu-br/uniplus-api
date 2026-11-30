namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using LinhaDoPredicado = (int Clausula, string Dado, Unifesspa.UniPlus.Regras.Enums.Operador Operador, System.Text.Json.JsonElement Valor);

/// <summary>
/// Leitura dos valores declarados de um domínio e dos valores selecionáveis de um dado de seleção.
/// </summary>
internal static class LeituraDosValoresDeDominio
{
    private static readonly string[] ChavesDoValorDeDominio = ["valorCodigo", "descricao", "ordem"];

    private static readonly string[] ChavesDoValorSelecionavel = ["valorCodigo", "descricao", "ordem", "orientacao"];

    /// <summary>
    /// Mesma técnica de <see cref="LeituraDosMetadadosDosDados.LerValoresDominio"/> para o campo nulo-ou-array. Cada item
    /// exige <c>ordem</c> (UNI-REQ-0072) — não negativa — e <c>valorCodigo</c> não
    /// pode se repetir dentro do array: o encoder nunca emite duas entradas para o mesmo valor.
    /// </summary>
    internal static IReadOnlyList<ValorDominioDeclaradoCongelado>? LerValoresDominioDeclarados(LeitorEnvelope leitor, JsonObject item, string pathPai)
    {
        string path = $"{pathPai}.opcoesDeclaradas";
        if (item["opcoesDeclaradas"] is not JsonNode node)
        {
            return null;
        }

        return node is JsonArray array
            ? LerValoresDeclarados(leitor, array, path, comOrientacao: false)
            : leitor.Recusar<IReadOnlyList<ValorDominioDeclaradoCongelado>?>($"'{path}' deveria ser um array ou null.");
    }

    private static List<ValorDominioDeclaradoCongelado>? LerValoresDeclarados(LeitorEnvelope leitor, JsonArray array, string path, bool comOrientacao)
    {
        List<ValorDominioDeclaradoCongelado> valores = [];
        HashSet<string> codigos = new(StringComparer.Ordinal);
        for (int i = 0; i < array.Count; i++)
        {
            ValorDominioDeclaradoCongelado? valor = LerValorDeclarado(leitor, leitor.ItemObjeto(array, i, path), $"{path}[{i}]", comOrientacao);
            if (valor is null || !AdicionarCodigo(leitor, codigos, valor.Codigo, path))
            {
                return null;
            }

            valores.Add(valor);
        }

        return valores;
    }

    private static bool AdicionarCodigo(LeitorEnvelope leitor, HashSet<string> codigos, string codigo, string path)
    {
        if (codigos.Add(codigo))
        {
            return true;
        }

        leitor.Recusar<object>($"'{path}': um valor aparece mais de uma vez.");
        return false;
    }

    private static ValorDominioDeclaradoCongelado? LerValorDeclarado(LeitorEnvelope leitor, JsonObject valorItem, string itemPath, bool comOrientacao)
    {
        leitor.ExigirChaves(valorItem, itemPath, comOrientacao ? ChavesDoValorSelecionavel : ChavesDoValorDeDominio);

        string codigo = leitor.TextoNaoVazio(valorItem, "valorCodigo", itemPath);
        string? descricao = leitor.TextoOpcional(valorItem, "descricao", itemPath);
        int ordem = leitor.Inteiro(valorItem, "ordem", itemPath);
        string? orientacao = comOrientacao ? leitor.TextoOpcional(valorItem, "orientacao", itemPath) : null;
        if (leitor.Falhou)
        {
            return null;
        }

        return ordem < 0
            ? leitor.Recusar<ValorDominioDeclaradoCongelado?>($"'{itemPath}.ordem' não pode ser negativa.")
            : new ValorDominioDeclaradoCongelado(codigo, descricao, ordem, orientacao);
    }

    /// <summary>
    /// As opções que o processo declarou, reconstruídas dos valores selecionáveis
    /// congelados dos dados coletados cuja fonte é o processo — o envelope não guarda uma segunda
    /// cópia delas. As dos dados de atendimento não entram: vêm do atendimento especializado, reposto à parte.
    /// </summary>
    internal static Result<IReadOnlyList<OpcaoDoDado>> ReconstruirOpcoesDeclaradas(
        IReadOnlyList<DadoColetado> dados,
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valoresSelecionaveis)
    {
        List<OpcaoDoDado> opcoes = [];
        foreach (DadoColetado dado in dados)
        {
            Result resultado = ReconstruirOpcoesDoDado(dado, valoresSelecionaveis, opcoes);
            if (resultado.IsFailure)
            {
                return Result<IReadOnlyList<OpcaoDoDado>>.Failure(resultado.Error!);
            }
        }

        return Result<IReadOnlyList<OpcaoDoDado>>.Success(opcoes);
    }

    private static Result ReconstruirOpcoesDoDado(
        DadoColetado dado, IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores, List<OpcaoDoDado> opcoes) =>
        !dado.OpcoesDoProcesso || AtendimentoEspecializado.GereOpcoesDoDado(dado.DadoCodigo)
            ? Result.Success()
            : AdicionarOpcoesDoDado(dado, valores.GetValueOrDefault(dado.DadoCodigo) ?? [], opcoes);

    private static Result AdicionarOpcoesDoDado(
        DadoColetado dado, IReadOnlyList<ValorDominioDeclaradoCongelado> valores, List<OpcaoDoDado> opcoes)
    {
        foreach (ValorDominioDeclaradoCongelado valor in valores)
        {
            Result<OpcaoDoDado> opcao = OpcaoDoDado.Criar(
                dado.DadoCodigo, valor.Codigo, valor.Descricao ?? string.Empty, valor.Ordem);
            if (opcao.IsFailure)
            {
                return Result.Failure(opcao.Error!);
            }

            opcoes.Add(opcao.Value!);
        }

        return Result.Success();
    }

    /// <summary>
    /// Os valores selecionáveis de um dado coletado (UNI-REQ-0072) — bicondicional
    /// com <paramref name="tipoDeCampo"/> (quando conhecido): <c>ESCOLHA_UNICA</c>/
    /// <c>ESCOLHA_MULTIPLA</c> exige array com cardinalidade mínima 1 (nunca vazio);
    /// <c>SIM_OU_NAO</c>/<c>NUMERO</c> exige <see langword="null"/>. Um envelope que descumpra a
    /// bicondicional em qualquer sentido — seletor mudo (<c>null</c> ou <c>[]</c> onde deveria
    /// ter opção), ou vocabulário pendurado num campo booleano/numérico — é malformado. Cada
    /// item exige <c>ordem</c> não negativa e
    /// <c>valorCodigo</c> sem repetição, mesma disciplina que
    /// <c>LerValoresDominioDeclarados</c> aplica a <c>opcoesDeclaradas</c>.
    /// </summary>
    internal static IReadOnlyList<ValorDominioDeclaradoCongelado>? LerValoresSelecionaveis(
        LeitorEnvelope leitor, JsonObject item, string pathPai, TipoDeCampo? tipoDeCampo)
    {
        string path = $"{pathPai}.valoresSelecionaveis";
        bool ehDadoDeSelecao = tipoDeCampo?.EhEscolha() ?? false;

        return item["valoresSelecionaveis"] switch
        {
            null => ehDadoDeSelecao
                ? Recusar(leitor, $"'{path}' é null, mas o tipo de campo é de seleção — campos de seleção exigem uma lista de opções.")
                : null,
            JsonArray array => tipoDeCampo is null ? null : LerVocabularioSelecionavel(leitor, array, path, ehDadoDeSelecao),
            _ => Recusar(leitor, $"'{path}' deveria ser um array ou null."),
        };
    }

    private static IReadOnlyList<ValorDominioDeclaradoCongelado>? LerVocabularioSelecionavel(
        LeitorEnvelope leitor, JsonArray array, string path, bool ehDadoDeSelecao)
    {
        if (!ehDadoDeSelecao)
        {
            return Recusar(
                leitor, $"'{path}' é um array, mas o tipo de campo não é de seleção — campos que não são de seleção não podem ter opções.");
        }

        return LerOpcoesDoSeletor(leitor, array, path);
    }

    private static IReadOnlyList<ValorDominioDeclaradoCongelado>? LerOpcoesDoSeletor(LeitorEnvelope leitor, JsonArray array, string path)
    {
        List<ValorDominioDeclaradoCongelado>? valores = LerValoresDeclarados(leitor, array, path, comOrientacao: true);

        // Um seletor publicado sem opção nenhuma não é respondível: o array vazio é malformado.
        return valores is { Count: 0 }
            ? Recusar(leitor, $"'{path}' é um array vazio, mas o tipo de campo é de seleção — a cardinalidade mínima é 1.")
            : valores;
    }

    private static IReadOnlyList<ValorDominioDeclaradoCongelado>? Recusar(LeitorEnvelope leitor, string motivo) =>
        leitor.Recusar<IReadOnlyList<ValorDominioDeclaradoCongelado>?>(motivo);
}

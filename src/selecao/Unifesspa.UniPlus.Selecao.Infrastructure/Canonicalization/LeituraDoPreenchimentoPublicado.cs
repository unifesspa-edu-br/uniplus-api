namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDoPreenchimentoPublicado
{
    private const string Caminho = "preenchimentoDasVagas";

    internal static PreenchimentoDasVagas? Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject? bloco = leitor.ObjetoOpcional(payload, Caminho, "$");
        if (bloco is null) return null;
        leitor.ExigirChaves(bloco, Caminho, "regraDeOcupacao", "regraDoQuadroDeRemanejamento", "regraDoMomentoDoRemanejamento", "ordemDeOcupacao", "quadroDeRemanejamento");
        ReferenciaRegra ocupacao = leitor.Regra<RegraDeOcupacaoDasVagas>(bloco, "regraDeOcupacao", Caminho);
        ReferenciaRegra quadro = leitor.Regra<RegraDoQuadroDeRemanejamento>(bloco, "regraDoQuadroDeRemanejamento", Caminho);
        ReferenciaRegra? momento = leitor.RegraOpcional<RegraDoMomentoDoRemanejamento>(bloco, "regraDoMomentoDoRemanejamento", Caminho);
        IReadOnlyList<string> ordem = leitor.Textos(bloco, "ordemDeOcupacao", Caminho);
        JsonArray linhas = leitor.Array(bloco, "quadroDeRemanejamento", Caminho);
        return leitor.Falhou ? null : Construir(leitor, ocupacao, quadro, momento, ordem, linhas);
    }

    private static PreenchimentoDasVagas? Construir(LeitorEnvelope leitor, ReferenciaRegra ocupacao, ReferenciaRegra quadro,
        ReferenciaRegra? momento, IReadOnlyList<string> ordem, JsonArray linhas)
    {
        List<LinhaDeclarada?> declaradas = LerLinhas(leitor, linhas);
        if (leitor.Falhou) return null;
        PreenchimentoDeclarado declarado = new(null, null, null, [.. ordem], declaradas);
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        List<FieldError> recusas = [.. forma.Recusas.Where(static erro => erro.Field != "regraDeOcupacao" && erro.Field != "regraDoQuadroDeRemanejamento")];
        return recusas.Count > 0 ? leitor.Propagar<PreenchimentoDasVagas>(recusas, Caminho) : PreenchimentoDasVagas.Criar(ocupacao, quadro, momento, forma.Itens);
    }

    private static List<LinhaDeclarada?> LerLinhas(LeitorEnvelope leitor, JsonArray linhas)
    {
        List<LinhaDeclarada?> resultado = [];
        for (int indice = 0; indice < linhas.Count && !leitor.Falhou; indice++) resultado.Add(LerLinha(leitor, linhas, indice));
        return resultado;
    }

    private static LinhaDeclarada LerLinha(LeitorEnvelope leitor, JsonArray linhas, int indice)
    {
        string caminho = $"{Caminho}.quadroDeRemanejamento[{indice}]";
        JsonObject linha = leitor.ItemObjeto(linhas, indice, Caminho + ".quadroDeRemanejamento");
        bool temDestinos = linha.ContainsKey("destinos");
        leitor.ExigirChaves(linha, caminho, temDestinos ? ["modalidadeCodigo", "destinos"] : ["modalidadeCodigo"]);
        string codigo = leitor.Texto(linha, "modalidadeCodigo", caminho, LimitesDoEnvelope.ModalidadeCodigo);
        IReadOnlyList<string>? destinos = temDestinos ? leitor.Textos(linha, "destinos", caminho) : null;
        if (temDestinos && !leitor.Falhou && destinos!.Count == 0) leitor.Malformado<object>(caminho + ".destinos", "esperado um array não vazio.");
        return new LinhaDeclarada(codigo, destinos);
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê a lista <c>ciclosNovos</c> do bloco <c>retificacao</c> e reconstrói a identidade de cada item pelos produtos
/// do cronograma e das etapas do mesmo documento: o item que nenhum produto do documento reconhece é recusado.
/// </summary>
internal static class LeituraDosCiclosNovos
{
    private const string Bloco = "retificacao";
    private const string Lista = "ciclosNovos";

    internal static IReadOnlyList<IdentidadeDoItemDoEdital> Ler(
        LeitorEnvelope leitor, JsonObject bloco, IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas)
    {
        JsonArray itens = leitor.Array(bloco, Lista, Bloco);
        List<IdentidadeDoItemDoEdital> itensDoDocumento = [.. IdentidadeDoItemDoEdital.Dos(fases, etapas).Values];
        List<IdentidadeDoItemDoEdital> lidos = [];
        for (int i = 0; !leitor.Falhou && i < itens.Count; i++)
        {
            lidos.Add(LerItem(leitor, itens, i, itensDoDocumento));
        }

        return leitor.Falhou ? [] : lidos;
    }

    private static IdentidadeDoItemDoEdital LerItem(
        LeitorEnvelope leitor, JsonArray itens, int indice, List<IdentidadeDoItemDoEdital> itensDoDocumento)
    {
        string caminho = $"{Bloco}.{Lista}[{indice}]";
        JsonObject item = leitor.ItemObjeto(itens, indice, $"{Bloco}.{Lista}");
        leitor.ExigirChaves(item, caminho, "lugar", "atoCodigo", "papel");
        string lugar = LerLugar(leitor, item, caminho);
        string atoCodigo = leitor.TextoNaoVazio(item, "atoCodigo", caminho);
        PapelDaPublicacaoPrevista papel = leitor.CodigoDeContrato<PapelDaPublicacaoPrevista>(item, "papel", caminho);

        return leitor.Falhou ? default! : Reconhecer(leitor, itensDoDocumento, caminho, lugar, atoCodigo, papel);
    }

    private static IdentidadeDoItemDoEdital Reconhecer(
        LeitorEnvelope leitor, List<IdentidadeDoItemDoEdital> itensDoDocumento, string caminho, string lugar, string atoCodigo, PapelDaPublicacaoPrevista papel) =>
        itensDoDocumento.Find(candidato =>
            candidato.Lugar == lugar && candidato.Papel == papel && string.Equals(candidato.AtoCodigo, atoCodigo, StringComparison.Ordinal))
        ?? leitor.Malformado<IdentidadeDoItemDoEdital>(caminho, "o item não existe no cronograma nem nas etapas deste documento.");

    private static string LerLugar(LeitorEnvelope leitor, JsonObject item, string caminho)
    {
        JsonObject lugar = leitor.Objeto(item, "lugar", caminho);
        leitor.ExigirChaves(lugar, $"{caminho}.lugar", "tipo", "id");
        string tipo = leitor.TextoNaoVazio(lugar, "tipo", $"{caminho}.lugar");
        Guid id = leitor.Identificador(lugar, "id", $"{caminho}.lugar");
        return leitor.Falhou ? string.Empty : tipo switch
        {
            "FASE" => $"fase:{id:D}",
            "ETAPA" => $"etapa:{id:D}",
            _ => leitor.Malformado<string>($"{caminho}.lugar.tipo", "esperado FASE ou ETAPA."),
        };
    }
}

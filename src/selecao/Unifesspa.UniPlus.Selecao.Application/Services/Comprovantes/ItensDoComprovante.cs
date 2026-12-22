namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// As respostas e os derivados do comprovante na visão solicitada: a mesma resolução de rótulo, tipo e valor da consulta
/// administrativa, sem a classificação, a base legal nem a revelação, que são da leitura de quem opera o processo.
/// </summary>
internal static class ItensDoComprovante
{
    public static IReadOnlyList<SecaoDoComprovanteDto> Secoes(InsumosDoComprovante insumos, DadosDaVersao dados) =>
        Secoes(
            CandidatoDoComprovante.SemOsDadosDoNome(insumos.Respostas), insumos.Comprovante.Grupos, dados,
            insumos.Visao == VisaoDoComprovante.Titular ? FormaDoIdentificador.Completo : FormaDoIdentificador.Mascarado);

    /// <summary>As respostas informadas, com o texto que a versão deu a cada campo.</summary>
    public static IReadOnlyList<SecaoDoComprovanteDto> Secoes(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        DadosDaVersao dados,
        FormaDoIdentificador forma)
    {
        Dictionary<string, string> titulos = TitulosDasOcorrencias.Dos(dados.Grupos, grupos);
        IReadOnlyList<SecaoDaInscricaoDto> secoes = ItensDaInscricao.Secoes(respostas, grupos, dados, podeRevelar: false, forma);

        return [.. secoes.Select(s => new SecaoDoComprovanteDto(s.Codigo, s.Titulo, Itens(s.Itens), [.. s.Grupos.Select(g => Grupo(g, titulos))]))];
    }

    public static IReadOnlyList<ItemDoComprovanteDto> Derivados(InsumosDoComprovante insumos, DadosDaVersao dados) =>
        Itens(ItensDaInscricao.Derivados(insumos.Comprovante.Derivados, dados));

    private static GrupoDoComprovanteDto Grupo(GrupoDaInscricaoDto grupo, Dictionary<string, string> titulos) =>
        new(
            grupo.Codigo,
            grupo.Rotulo,
            [.. grupo.Ocorrencias.Select(o => new OcorrenciaDoComprovanteDto(o.Id, titulos.GetValueOrDefault(o.Id, o.Id), Itens(o.Itens)))]);

    private static List<ItemDoComprovanteDto> Itens(IEnumerable<ItemDeRespostaDto> itens) =>
        [.. itens.Select(static i => new ItemDoComprovanteDto(i.Rotulo, i.Descricao, i.Tipo, i.Componente, ValorInformado(i.Valor)))];

    // O nulo do JSON não é omitido na saída, e o contrato diz que o item não respondido sai sem o valor.
    private static JsonElement? ValorInformado(JsonElement? valor) => valor is { ValueKind: JsonValueKind.Null } ? null : valor;
}

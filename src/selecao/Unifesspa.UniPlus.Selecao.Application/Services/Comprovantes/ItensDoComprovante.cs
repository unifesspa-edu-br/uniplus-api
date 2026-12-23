namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>
/// As respostas e os derivados do comprovante na visão solicitada: a mesma resolução de rótulo, tipo e valor da consulta
/// administrativa, sem a classificação, a base legal nem a revelação, que são da leitura de quem opera o processo.
/// </summary>
internal static class ItensDoComprovante
{
    public static IReadOnlyList<SecaoDoComprovanteDto> Secoes(ComprovanteLido lido, DadosDaVersao dados)
    {
        Dictionary<string, string> titulos = TitulosDasOcorrencias.Dos(dados.Grupos, lido.Comprovante.Grupos);
        IReadOnlyList<SecaoDaInscricaoDto> secoes = ItensDaInscricao.Secoes(
            CandidatoDoComprovante.SemOsDadosDoNome(lido.Respostas), lido.Comprovante.Grupos, dados, podeRevelar: false,
            lido.Visao == VisaoDoComprovante.Titular ? FormaDoIdentificador.Completo : FormaDoIdentificador.Mascarado);

        return [.. secoes.Select(s => new SecaoDoComprovanteDto(s.Codigo, s.Titulo, Itens(s.Itens), [.. s.Grupos.Select(g => Grupo(g, titulos))]))];
    }

    public static IReadOnlyList<ItemDoComprovanteDto> Derivados(ComprovanteLido lido, DadosDaVersao dados) =>
        Itens(ItensDaInscricao.Derivados(lido.Comprovante.Derivados, dados));

    private static GrupoDoComprovanteDto Grupo(GrupoDaInscricaoDto grupo, Dictionary<string, string> titulos) =>
        new(
            grupo.Codigo,
            grupo.Rotulo,
            [.. grupo.Ocorrencias.Select(o => new OcorrenciaDoComprovanteDto(o.Id, titulos.GetValueOrDefault(o.Id, o.Id), Itens(o.Itens)))]);

    private static List<ItemDoComprovanteDto> Itens(IEnumerable<ItemDeRespostaDto> itens) =>
        [.. itens.Select(static i => new ItemDoComprovanteDto(i.Rotulo, i.Descricao, i.Tipo, i.Componente, i.Valor))];
}

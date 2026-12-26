namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As respostas e os derivados do comprovante na visão solicitada: a mesma resolução de rótulo, tipo e valor da consulta
/// administrativa, sem a classificação, a base legal nem a revelação, que são da leitura de quem opera o processo.
/// </summary>
internal static class ItensDoComprovante
{
    private static readonly CodigoComRotulo<ExibicaoDoValorDoItem> ExibidoComoCpf =
        CodigoComRotulo<ExibicaoDoValorDoItem>.De(ExibicaoDoValorDoItem.Cpf);

    public static IReadOnlyList<SecaoDoComprovanteDto> Secoes(ComprovanteLido lido, DadosDaVersao dados)
    {
        Dictionary<string, string> titulos = TitulosDasOcorrencias.Dos(dados.Grupos, lido.Comprovante.Grupos);
        IReadOnlyList<SecaoDaInscricaoDto> secoes = ItensDaInscricao.Secoes(
            CandidatoDoComprovante.SemOsDadosDoNome(lido.Respostas), lido.Grupos, dados, podeRevelar: false,
            lido.Visao == VisaoDoComprovante.Titular ? FormaDoIdentificador.Completo : FormaDoIdentificador.Mascarado);

        return [.. secoes.Select(s => new SecaoDoComprovanteDto(
            s.Codigo, s.Titulo, Itens(s.Itens), [.. s.Grupos.Select(g => Grupo(g, titulos, lido.NumerosDasOcorrencias))]))];
    }

    public static IReadOnlyList<ItemDoComprovanteDto> Derivados(ComprovanteLido lido, DadosDaVersao dados) =>
        Itens(ItensDaInscricao.Derivados(lido.Comprovante.Derivados, dados));

    private static GrupoDoComprovanteDto Grupo(GrupoDaInscricaoDto grupo, Dictionary<string, string> titulos,
        IReadOnlyDictionary<CodigoDoDadoNaOcorrencia, JsonElement> numeros) =>
        new(
            grupo.Codigo,
            grupo.Rotulo,
            [.. grupo.Ocorrencias.Select(o => new OcorrenciaDoComprovanteDto(
                o.Id, titulos.GetValueOrDefault(o.Id, o.Id), Itens(ComCpfsDoDono(grupo.Codigo, o, numeros))))]);

    // Toda resposta com formato de CPF é montada mascarada. A que veio da área cifrada só chega ao dono, que a vê completa; os
    // demais números de documento já saem completos para ele.
    private static IEnumerable<ItemDeRespostaDto> ComCpfsDoDono(
        string grupo, OcorrenciaDaInscricaoDto ocorrencia, IReadOnlyDictionary<CodigoDoDadoNaOcorrencia, JsonElement> numeros) =>
        ocorrencia.Itens.Select(item => item.Componente == ExibidoComoCpf
            && numeros.TryGetValue(new(grupo, ocorrencia.Id, item.DadoCodigo), out JsonElement numero)
                ? item with { Valor = PorExtenso(numero) }
                : item);

    private static JsonElement PorExtenso(JsonElement numero) =>
        numero.ValueKind == JsonValueKind.String && Cpf.Criar(numero.GetString()) is { IsSuccess: true } cpf
            ? JsonSerializer.SerializeToElement(cpf.Value!.Formatado)
            : numero;

    private static List<ItemDoComprovanteDto> Itens(IEnumerable<ItemDeRespostaDto> itens) =>
        [.. itens.Select(static i => new ItemDoComprovanteDto(i.Rotulo, i.Descricao, i.Tipo, i.Componente, i.Valor))];
}

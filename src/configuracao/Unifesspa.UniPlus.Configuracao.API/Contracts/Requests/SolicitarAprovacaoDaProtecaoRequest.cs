namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Corpo da solicitação: os itens que o administrador envia à proteção de dados; item repetido conta uma vez.</summary>
public sealed record SolicitarAprovacaoDaProtecaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    IReadOnlyList<ItemParaSolicitarRequest?>? Itens)
{
    public IReadOnlyList<ItemParaSolicitarDto?> ParaItens() =>
        [.. (Itens ?? []).Select(static i => i is null ? null : new ItemParaSolicitarDto(i.Cadastro, i.Id))];
}

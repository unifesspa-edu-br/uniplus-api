namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using System.Text.Json.Serialization;

/// <summary>A votação encerrada a pedido de quem conduz a banca.</summary>
/// <param name="VotacaoId">O identificador do encerramento.</param>
/// <param name="NumeroDaVotacao">A votação encerrada.</param>
/// <param name="NovaVotacao">A votação aberta em seguida, quando a encerrada termina sem decidir e o edital manda votar de novo.</param>
public sealed record EncerramentoDaVotacaoDto(
    Guid VotacaoId,
    int NumeroDaVotacao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NovaVotacao);

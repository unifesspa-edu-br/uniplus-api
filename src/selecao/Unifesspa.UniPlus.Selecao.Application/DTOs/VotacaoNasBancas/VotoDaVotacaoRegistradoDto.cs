namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using System.Text.Json.Serialization;

/// <summary>O voto registrado.</summary>
/// <param name="VotoId">O identificador do voto.</param>
/// <param name="NumeroDaVotacao">A votação em que o voto entrou.</param>
/// <param name="VotacaoEncerrada">Se este voto encerrou a votação.</param>
/// <param name="NovaVotacao">A votação aberta por este voto, quando a anterior termina sem decidir e o edital manda votar de novo.</param>
public sealed record VotoDaVotacaoRegistradoDto(
    Guid VotoId,
    int NumeroDaVotacao,
    bool VotacaoEncerrada,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NovaVotacao);

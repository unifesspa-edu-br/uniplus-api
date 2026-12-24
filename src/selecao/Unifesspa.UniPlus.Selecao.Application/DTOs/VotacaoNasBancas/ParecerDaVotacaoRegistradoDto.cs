namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using System.Text.Json.Serialization;

/// <summary>O parecer registrado sobre a votação que decidiu o cadastro.</summary>
/// <param name="ParecerId">O identificador do parecer.</param>
/// <param name="NumeroDaVotacao">A votação de que o parecer é.</param>
/// <param name="RegistradoEm">O instante do registro.</param>
/// <param name="ETag">A versão nova do cadastro, devolvida no cabeçalho ETag.</param>
public sealed record ParecerDaVotacaoRegistradoDto(
    Guid ParecerId,
    int NumeroDaVotacao,
    DateTimeOffset RegistradoEm,
    [property: JsonIgnore] string ETag);

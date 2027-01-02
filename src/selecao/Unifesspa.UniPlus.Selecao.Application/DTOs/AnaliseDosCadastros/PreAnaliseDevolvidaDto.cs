namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

/// <summary>A pré-análise devolvida a quem a concluiu.</summary>
/// <param name="PreAnaliseId">O identificador da pré-análise.</param>
/// <param name="RegistradoEm">O instante da devolução.</param>
/// <param name="ETag">A versão nova da pré-análise. Vai no cabeçalho <c>ETag</c>, e não no corpo.</param>
public sealed record PreAnaliseDevolvidaDto(Guid PreAnaliseId, DateTimeOffset RegistradoEm, [property: JsonIgnore] string ETag);

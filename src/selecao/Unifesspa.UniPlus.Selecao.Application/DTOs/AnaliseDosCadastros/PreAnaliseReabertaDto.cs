namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A pré-análise reaberta, com a situação em que o cadastro ficou.</summary>
public sealed record PreAnaliseReabertaDto(Guid AvaliacaoId,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao, DateTimeOffset RegistradoEm,
    [property: JsonIgnore] string ETag);

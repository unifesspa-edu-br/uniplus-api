namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

using Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A devolução registrada e a situação em que o cadastro ficou.</summary>
/// <param name="ETag">A versão nova do cadastro, devolvida no cabeçalho ETag.</param>
public sealed record CadastroDevolvidoDto(Guid AvaliacaoId, Guid DevolucaoId, DateTimeOffset DevolvidaEm,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao,
    [property: JsonIgnore] string ETag);

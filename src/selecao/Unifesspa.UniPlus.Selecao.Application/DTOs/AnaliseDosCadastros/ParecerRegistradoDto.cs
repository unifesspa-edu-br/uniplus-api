namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;

using System.Text.Json.Serialization;

using Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O parecer registrado e a situação em que o cadastro ficou.</summary>
/// <param name="Numero">Quantos pareceres o cadastro já teve, contando este.</param>
/// <param name="ETag">A versão nova do cadastro, devolvida no cabeçalho ETag.</param>
public sealed record ParecerRegistradoDto(Guid AvaliacaoId, Guid ParecerId, int Numero, DateTimeOffset RegistradoEm,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao,
    [property: JsonIgnore] string ETag);

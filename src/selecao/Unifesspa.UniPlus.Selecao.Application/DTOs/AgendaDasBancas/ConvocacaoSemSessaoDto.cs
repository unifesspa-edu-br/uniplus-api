namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

/// <summary>Uma convocação encaminhada à banca que ainda não tem sessão.</summary>
/// <param name="ConvocacaoId">A convocação da pessoa.</param>
/// <param name="ChamadaId">A chamada da convocação.</param>
/// <param name="NumeroInscricao">O número da inscrição da pessoa.</param>
/// <param name="Nome">O nome de exibição da pessoa, o social quando ela o prefere.</param>
public sealed record ConvocacaoSemSessaoDto(
    Guid ConvocacaoId,
    Guid ChamadaId,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome)
{
    // A impressão padrão do registro não mostra o número nem o nome.
    public override string ToString() => nameof(ConvocacaoSemSessaoDto);
}

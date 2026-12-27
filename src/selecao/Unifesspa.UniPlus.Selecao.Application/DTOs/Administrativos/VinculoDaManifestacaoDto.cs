namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O vínculo ativo da pessoa que confirmou interesse.</summary>
public sealed record VinculoDaManifestacaoDto(
    Guid ManifestacaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CodigoComRotulo<SituacaoDoVinculoAtivo>? VinculoAtivo)
{
    public override string ToString() => nameof(VinculoDaManifestacaoDto);
}

namespace Unifesspa.UniPlus.Autorizacao.Application.Mappings;

using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;

/// <summary>Mapeamento <see cref="VersaoDoTermoDeConfidencialidade"/> para os DTOs do termo. O autor da publicação nunca é exposto.</summary>
public static class TermoMapping
{
    /// <param name="vigenteId">A versão vigente agora; nula se nenhuma foi publicada.</param>
    public static VersaoDoTermoDto ToDto(VersaoDoTermoDeConfidencialidade v, Guid? vigenteId)
    {
        ArgumentNullException.ThrowIfNull(v);

        return new VersaoDoTermoDto
        {
            Id = v.Id,
            Numero = v.Numero,
            Texto = v.Texto,
            Resumo = v.Resumo,
            Ato = v.Ato,
            PublicadaEm = v.PublicadaEm,
            Vigente = v.Id == vigenteId,
            ExigeNovoAceiteDeQuemJaTemAcesso = v.ExigeNovoAceite,
        };
    }

    public static VersaoDoTermoResumoDto ToResumo(VersaoDoTermoDeConfidencialidade v, Guid? vigenteId)
    {
        ArgumentNullException.ThrowIfNull(v);

        return new VersaoDoTermoResumoDto
        {
            Id = v.Id,
            Numero = v.Numero,
            Resumo = v.Resumo,
            Ato = v.Ato,
            PublicadaEm = v.PublicadaEm,
            Vigente = v.Id == vigenteId,
            ExigeNovoAceiteDeQuemJaTemAcesso = v.ExigeNovoAceite,
        };
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O envio que o comprovante registra, lido do comprovante e apresentado na zona institucional.</summary>
internal static class EnvioDoComprovante
{
    public static EnvioDoComprovanteDto De(ComprovanteInscricao comprovante) => new(
        comprovante.NumeroInscricao,
        comprovante.Instante,
        FusoHorarioDto.Institucional,
        comprovante.HashIntegridade);
}

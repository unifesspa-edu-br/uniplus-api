namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;
using Domain.Entities;
using DTOs;
using Kernel.Results;

public sealed class ConsultaDaInscricaoDoTitular(LeituraDaInscricao leitura, IEnviosDeFormulario envios)
{
    public async Task<Result<InscricaoDto>> LerAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        Result<InscricaoDto> resultado = await leitura.LerAsync(inscricao, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado;
        }
        IReadOnlyList<EnvioDeFormulario> enviados = await envios.PorInscricaoAsync(
            inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
        return Result<InscricaoDto>.Success(resultado.Value! with { FormulariosEnviados = enviados });
    }
}

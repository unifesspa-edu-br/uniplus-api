namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class LeituraDaVersaoPublicada
{
    public static Result<VersaoPublicada> DaVersaoLida(VersaoConfiguracao versao, Result<EnvelopeReidratado> leitura, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(versao);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(logger);
        if (leitura.IsFailure)
        {
            return Result<VersaoPublicada>.Failure(RecusaDaVersaoPublicadaIlegivel.De(
                logger, versao.ProcessoSeletivoId, versao.NumeroVersao, leitura.Error!.Code, "desconhecida", "desconhecido"));
        }
        return Result<VersaoPublicada>.Success(new(versao.ProcessoSeletivoId, versao.NumeroVersao, versao.VigenteAPartirDe, versao.ConfiguracaoCongelada));
    }
}

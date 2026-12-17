namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class ExportarVersaoPublicadaQueryHandler
{
    public static async Task<Result<VersaoPublicadaExportadaDto>> Handle(ExportarVersaoPublicadaQuery query, IProcessoSeletivoRepository repositorio, IProjecaoDaVersaoPublicada projecao, IRegistroCodecsEnvelope registro, TimeProvider relogio, ILogger<ExportarVersaoPublicadaQuery> logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        ConferirDependencias(projecao, registro, relogio, logger);
        Result<VersaoConfiguracao> resultado = query.Versao is int numero
            ? await SelecaoDaVersaoPorNumero.ObterAsync(query.ProcessoSeletivoId, numero, repositorio, cancellationToken).ConfigureAwait(false)
            : await SelecaoDaVersaoVigente.ObterAsync(query.ProcessoSeletivoId, relogio.GetUtcNow(), repositorio, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return Result<VersaoPublicadaExportadaDto>.Failure(resultado.Error!);
        }
        return Exportar(resultado.Value!, registro, projecao, logger);
    }

    private static void ConferirDependencias(IProjecaoDaVersaoPublicada projecao, IRegistroCodecsEnvelope registro, TimeProvider relogio, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(projecao);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(logger);
    }

    private static Result<VersaoPublicadaExportadaDto> Exportar(VersaoConfiguracao versao, IRegistroCodecsEnvelope registro, IProjecaoDaVersaoPublicada projecao, ILogger logger)
    {
        Result<VersaoPublicada> leitura = LeituraDaVersaoPublicada.DaVersaoLida(versao, registro.Reidratar(versao), logger);
        if (leitura.IsFailure)
        {
            return Result<VersaoPublicadaExportadaDto>.Failure(leitura.Error!);
        }
        Result<JsonObject> documento = projecao.Projetar(leitura.Value!);
        if (documento.IsFailure)
        {
            return Result<VersaoPublicadaExportadaDto>.Failure(documento.Error!);
        }
        return Result<VersaoPublicadaExportadaDto>.Success(new(documento.Value!, versao.ETag));
    }
}

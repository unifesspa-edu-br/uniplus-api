namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Os motivos com que a banca decide, como uma versão publicada do edital os declara.</summary>
internal static class MotivosDaBancaNaVersao
{
    /// <summary>
    /// Os motivos que o edital deu à etapa da banca, só dos tipos de decisão que ela avalia, na ordem de tipo e de código.
    /// O motivo de falta de envio dos documentos é aplicado pelo sistema e não vai à banca.
    /// </summary>
    internal static async Task<IReadOnlyList<MotivoParaDecidirDto>> LerAsync(IMotivoDeDecisaoDoProcessoRepository motivos,
        Guid processoId, int numeroDaVersao, BancaDaEtapa banca, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? daVersao = await motivos
            .ListarDaVersaoPublicadaAsync(processoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);
        return ParaDecidir(banca, daVersao ?? []);
    }

    internal static IReadOnlyList<MotivoParaDecidirDto> ParaDecidir(BancaDaEtapa banca, IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao) =>
        [.. daVersao
            .Where(motivo => motivo.Lugar.EtapaProcessoId == banca.EtapaProcessoId && banca.Tipo.AvaliaODecisao(motivo.Tipo) && !motivo.EhDaFaltaDeEnvio)
            .OrderBy(static motivo => motivo.Tipo).ThenBy(static motivo => motivo.Codigo.Valor, StringComparer.Ordinal)
            .Select(static motivo => new MotivoParaDecidirDto(motivo.MotivoDeDecisaoOrigemId, CodigoComRotulo<TipoMotivoDeDecisao>.De(motivo.Tipo),
                motivo.Codigo.Valor, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido)))];
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O parecer sobre a própria inscrição, com o motivo que a versão publicada declara, sem quem o deu e sem votos.</summary>
internal static class ParecerDaVersaoPublicada
{
    public static MotivoDeDecisaoDoProcesso Motivo(
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao, ParecerDaPessoaNaClassificacao parecer, BancaNaVersaoPublicada banca) =>
        daVersao.FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == parecer.MotivoId
            && motivo.Tipo == TipoMotivoDeDecisao.Classificacao
            && motivo.Lugar == banca.Lugar)
        ?? throw DadoAusenteNaVersao.Erro(parecer.VersaoConfiguracaoId, "o motivo do parecer");

    public static async Task<ParecerDoResultadoDto> DescreverAsync(
        ParecerDaPessoaNaClassificacao parecer,
        MotivoDeDecisaoDoProcesso motivo,
        ICifradorDeTextoSensivel cifrador,
        CancellationToken cancellationToken)
    {
        TextoSensivel? texto = parecer.TextoComplementar is { } cifrado
            ? await cifrador.DecifrarAsync(cifrado, cancellationToken).ConfigureAwait(false)
            : null;

        return new(new(motivo.Codigo.Valor, motivo.Descricao), parecer.ItensDescumpridos, texto?.ParaTexto());
    }
}

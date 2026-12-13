namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Queries.ProcessosSeletivos;

using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A resposta ao salvar: a avaliação do que ficou gravado, com os documentos e os arquivos do candidato. A avaliação não se
/// grava: o rascunho a recalcula.
/// </summary>
public sealed class RespostaDoRascunho(VisaoDaInscricaoDoCandidato visao, PreparacaoDaAvaliacaoDaInscricao preparacao, IEnderecoNoAcervoPublico enderecos)
{
    public async Task<Result<InscricaoDto>> ResponderAsync(PedidoDoRascunho pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        ArquivosDaInscricao arquivos = await visao.Documentos.CarregarParaOCandidatoAsync(pedido.Inscricao, pedido.Correcoes, pedido.Envio.Instante, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> avaliada = await AvaliarOGravadoAsync(pedido, arquivos.DosEnviados(), cancellationToken).ConfigureAwait(false);
        return avaliada.IsFailure
            ? Result<InscricaoDto>.ValidationFailure(avaliada.Errors)
            : await ProjetarAsync(pedido, avaliada.Value!, arquivos, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ResultadoDaAvaliacaoDaInscricao>> AvaliarOGravadoAsync(
        PedidoDoRascunho pedido, ArquivosDaInscricao arquivos, CancellationToken cancellationToken) =>
        await preparacao.AvaliarAsync(
            pedido.InscricaoDeAvaliacao,
            pedido.Contexto,
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
            pedido.Envio,
            arquivos,
            cancellationToken, pedido.Inscricao.Formulario.Preenchimento).ConfigureAwait(false);

    private async Task<Result<InscricaoDto>> ProjetarAsync(
        PedidoDoRascunho pedido, ResultadoDaAvaliacaoDaInscricao avaliada, ArquivosDaInscricao arquivos, CancellationToken cancellationToken)
    {
        Result<AvaliacaoDaInscricaoDto> projetada = ProjecaoDaAvaliacaoDaInscricao.Projetar(avaliada, pedido.Contexto, enderecos, arquivos);
        if (projetada.IsFailure)
        {
            return Result<InscricaoDto>.ValidationFailure(projetada.Errors);
        }
        IReadOnlyList<EnvioDeFormulario> enviados = await visao.EnviosAsync(pedido.InscricaoDeAvaliacao, cancellationToken).ConfigureAwait(false);
        EscolhasDeCursoDaInscricaoDto escolhas = InscricaoDto.EscolhasDe(pedido.InscricaoDeAvaliacao, pedido.Contexto.Admitidas.OpcoesDeCurso, pedido.Contexto.OfertasDeCurso);
        return Result<InscricaoDto>.Success(InscricaoDto.De(pedido.InscricaoDeAvaliacao, projetada.Value!, escolhas, enviados));
    }
}

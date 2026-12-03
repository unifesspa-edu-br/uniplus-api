namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Projeta o preenchimento gravado com a avaliação e os documentos da versão fixada.</summary>
public sealed class LeituraDaInscricao(
    VersaoDaInscricaoResolver versao,
    ContextoDaVersaoFixadaResolver contexto,
    VisaoDaInscricaoDoCandidato visao,
    PreparacaoDaAvaliacaoDaInscricao preparacao,
    EnderecosDosDocumentosDoAto enderecos,
    IResolvedorFusoInstitucional resolvedorFuso,
    TimeProvider timeProvider)
{
    public async Task<Result<InscricaoDto>> LerAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        DateTimeOffset instante = timeProvider.GetUtcNow();
        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        if (fuso.IsFailure)
        {
            return Result<InscricaoDto>.Failure(fuso.Error!);
        }
        Result adotada = await versao.AdotarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        return adotada.IsFailure
            ? Result<InscricaoDto>.Failure(adotada.Error!)
            : await LerNaVersaoAsync(inscricao, new EnvioDasRespostas(instante, fuso.Value!), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> LerNaVersaoAsync(Inscricao inscricao, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        (Inscricao atual, CorrecoesDaInscricao? correcoes) = await visao.ObterAsync(inscricao, cancellationToken).ConfigureAwait(false);
        Result<ContextoDaVersaoFixada> fixado = await contexto.ResolverAsync(
            inscricao.Formulario.VersaoFormularioId, inscricao.ProcessoSeletivoId,
            atual.Formulario.Preenchimento.Opcoes.Primeira, atual.Formulario.Preenchimento.Opcoes.Segunda, cancellationToken).ConfigureAwait(false);
        return fixado.IsFailure
            ? Result<InscricaoDto>.Failure(fixado.Error!)
            : await AvaliarEProjetarAsync(atual, fixado.Value!, envio, correcoes, inscricao.Formulario.Preenchimento, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> AvaliarEProjetarAsync(
        Inscricao inscricao, ContextoDaVersaoFixada fixado, EnvioDasRespostas envio, CorrecoesDaInscricao? correcoes, PreenchimentoDoCandidato original, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao arquivos = await visao.Documentos.CarregarAsync(inscricao.Id, correcoes, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = await preparacao.AvaliarAsync(inscricao, fixado,
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal), envio, arquivos, cancellationToken, original).ConfigureAwait(false);
        return avaliacao.IsFailure
            ? Result<InscricaoDto>.Failure(avaliacao.Error!)
            : await ProjetarAsync(inscricao, fixado, avaliacao.Value!, correcoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> ProjetarAsync(
        Inscricao inscricao, ContextoDaVersaoFixada fixado, ResultadoDaAvaliacaoDaInscricao avaliacao, CorrecoesDaInscricao? correcoes, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao arquivos = await visao.Documentos.CarregarParaOCandidatoAsync(inscricao.Id, correcoes, cancellationToken).ConfigureAwait(false);
        DocumentosDoAtoNoAcervo acervo = await enderecos.DoAtoAsync(inscricao.ProcessoSeletivoId, fixado.AtoCriadorId, cancellationToken).ConfigureAwait(false);
        Result<AvaliacaoDaInscricaoDto> projetada = ProjecaoDaAvaliacaoDaInscricao.Projetar(avaliacao, fixado, acervo, arquivos.ParaOCandidato());
        return projetada.IsFailure
            ? Result<InscricaoDto>.Failure(projetada.Error!)
            : Result<InscricaoDto>.Success(InscricaoDto.De(inscricao, projetada.Value!, fixado.Admitidas.OpcoesDeCurso.Numero ?? 1, fixado.OfertasDeCurso));
    }
}

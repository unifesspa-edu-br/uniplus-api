namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;
using DTOs.Comprovantes;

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
    IEnderecoNoAcervoPublico enderecos,
    RelogioDoEnvio relogio,
    PrazoDaCorrecaoDaInscricao prazoDaCorrecao)
{
    public async Task<Result<InscricaoDto>> LerAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        Result<EnvioDasRespostas> envio = relogio.Agora();
        if (envio.IsFailure)
        {
            return Result<InscricaoDto>.Failure(envio.Error!);
        }
        Result adotada = await versao.AdotarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        return adotada.IsFailure
            ? Result<InscricaoDto>.Failure(adotada.Error!)
            : await LerNaVersaoAsync(inscricao, envio.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> LerNaVersaoAsync(Inscricao inscricao, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        (Inscricao atual, CorrecoesDaInscricao? correcoes) = await visao.ObterAsync(inscricao, cancellationToken).ConfigureAwait(false);
        Result<ContextoDaVersaoFixada> fixado = await contexto.ResolverAsync(
            inscricao.Formulario.VersaoFormularioId, inscricao.ProcessoSeletivoId,
            atual.Formulario.Preenchimento.Opcoes.Primeira, atual.Formulario.Preenchimento.Opcoes.Segunda, cancellationToken).ConfigureAwait(false);
        return fixado.IsFailure
            ? Result<InscricaoDto>.Failure(fixado.Error!)
            : await AvaliarEProjetarAsync(atual, fixado.Value!, envio, correcoes, inscricao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> AvaliarEProjetarAsync(
        Inscricao inscricao, ContextoDaVersaoFixada fixado, EnvioDasRespostas envio, CorrecoesDaInscricao? correcoes, Inscricao original, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao arquivos = await visao.Documentos.CarregarParaOCandidatoAsync(original, correcoes, envio.Instante, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = await preparacao.AvaliarAsync(inscricao, fixado,
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal), envio, arquivos.DosEnviados(), cancellationToken, original.Formulario.Preenchimento).ConfigureAwait(false);
        return avaliacao.IsFailure
            ? Result<InscricaoDto>.Failure(avaliacao.Error!)
            : await ProjetarAsync(inscricao, fixado, avaliacao.Value!, arquivos, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InscricaoDto>> ProjetarAsync(
        Inscricao inscricao, ContextoDaVersaoFixada fixado, ResultadoDaAvaliacaoDaInscricao avaliacao, ArquivosDaInscricao arquivos, CancellationToken cancellationToken)
    {
        Result<AvaliacaoDaInscricaoDto> projetada = ProjecaoDaAvaliacaoDaInscricao.Projetar(avaliacao, fixado, enderecos, arquivos);
        if (projetada.IsFailure)
        {
            return Result<InscricaoDto>.Failure(projetada.Error!);
        }
        AlteracaoNaoEnviadaDto? alteracao = AlteracaoNaoEnviadaDaInscricao.Ler(inscricao, arquivos);
        PrazoDaCorrecaoDto? prazo = await prazoDaCorrecao.LerAsync(inscricao, vale: true, cancellationToken).ConfigureAwait(false);
        InscricaoDto resposta = await visao.MontarRespostaAsync(inscricao, fixado, projetada.Value!, cancellationToken, alteracao, prazo).ConfigureAwait(false);
        return Result<InscricaoDto>.Success(resposta);
    }
}

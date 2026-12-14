namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;
using DTOs.Comprovantes;

using Services;

public sealed class VisaoDaInscricaoDoCandidato(ICorrecaoPendenteRepository repositorio, DocumentosEnviadosDaInscricao documentos, IEnviosDeFormulario envios)
{
    public DocumentosEnviadosDaInscricao Documentos => documentos;

    public async Task<InscricaoDto> MontarRespostaAsync(
        Inscricao inscricao, ContextoDaVersaoFixada contexto, AvaliacaoDaInscricaoDto avaliacao, CancellationToken cancellationToken, AlteracaoNaoEnviadaDto? alteracaoNaoEnviada = null, PrazoDaCorrecaoDto? prazoDaCorrecao = null)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(contexto);
        IReadOnlyList<EnvioDeFormulario> enviados = await envios.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
        EscolhasDeCursoDaInscricaoDto escolhas = InscricaoDto.EscolhasDe(inscricao, contexto.Admitidas.OpcoesDeCurso, contexto.OfertasDeCurso);
        return InscricaoDto.De(inscricao, avaliacao, escolhas, enviados, alteracaoNaoEnviada, prazoDaCorrecao);
    }

    public async Task<(Inscricao Inscricao, CorrecoesDaInscricao? Correcoes)> ObterAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        CorrecoesDaInscricao? correcoes = inscricao.EhRascunho ? null
            : await repositorio.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        return (inscricao, correcoes);
    }
}

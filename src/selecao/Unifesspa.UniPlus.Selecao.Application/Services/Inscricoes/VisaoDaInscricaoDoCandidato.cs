namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

public sealed class VisaoDaInscricaoDoCandidato(ICorrecaoPendenteRepository repositorio, DocumentosEnviadosDaInscricao documentos)
{
    public DocumentosEnviadosDaInscricao Documentos => documentos;

    public async Task<(Inscricao Inscricao, CorrecoesDaInscricao? Correcoes)> ObterAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        CorrecoesDaInscricao? correcoes = inscricao.EhRascunho ? null
            : await repositorio.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        return (correcoes is null ? inscricao : inscricao.ComAsCorrecoes(correcoes), correcoes);
    }
}

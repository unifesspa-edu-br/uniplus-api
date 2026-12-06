namespace Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

public static class CopiaDoArquivoDoModeloHandler
{
    public static async Task Handle(CopiaDoArquivoDoModeloSolicitadaEvent evento, IModeloDeDocumentoRepository modelos,
        IAcervoDosModelos acervo, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(modelos);
        ArgumentNullException.ThrowIfNull(acervo);
        ArgumentNullException.ThrowIfNull(clock);
        ModeloDeDocumento? modelo = await modelos.ObterPorIdParaLeituraAsync(evento.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo?.Situacao != SituacaoDoModeloDeDocumento.Ativo) return;
        ArquivoDoModeloDeDocumento? arquivo = modelo.Arquivos.FirstOrDefault(a => a.Id == evento.ArquivoId);
        if (arquivo?.Situacao != SituacaoDoArquivoDoModelo.Confirmado || arquivo.CopiadoAoAcervoEm is not null) return;
        await acervo.CopiarAsync(arquivo, cancellationToken).ConfigureAwait(false);
        await modelos.MarcarCopiadoAoAcervoAsync(arquivo.Id, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}

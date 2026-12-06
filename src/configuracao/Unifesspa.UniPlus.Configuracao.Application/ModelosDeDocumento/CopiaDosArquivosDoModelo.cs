namespace Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

public static class CopiaDosArquivosDoModeloHandler
{
    public static Task Handle(ModeloDeDocumentoAtivadoEvent evento, IModeloDeDocumentoRepository modelos,
        IAcervoDosModelos acervo, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(modelos);
        ArgumentNullException.ThrowIfNull(acervo);
        ArgumentNullException.ThrowIfNull(clock);
        return CopiarAsync(evento.ModeloId, modelos, acervo, clock, cancellationToken);
    }

    public static Task Handle(ArquivoDoModeloConfirmadoEvent evento, IModeloDeDocumentoRepository modelos,
        IAcervoDosModelos acervo, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        ArgumentNullException.ThrowIfNull(modelos);
        ArgumentNullException.ThrowIfNull(acervo);
        ArgumentNullException.ThrowIfNull(clock);
        return CopiarAsync(evento.ModeloId, modelos, acervo, clock, cancellationToken);
    }

    private static async Task CopiarAsync(Guid modeloId, IModeloDeDocumentoRepository modelos,
        IAcervoDosModelos acervo, TimeProvider clock, CancellationToken cancellationToken)
    {
        ModeloDeDocumento? modelo = await modelos.ObterPorIdParaLeituraAsync(modeloId, cancellationToken).ConfigureAwait(false);
        if (modelo?.Situacao != SituacaoDoModeloDeDocumento.Ativo) return;
        foreach (ArquivoDoModeloDeDocumento arquivo in modelo.Arquivos.Where(a => a.Situacao == SituacaoDoArquivoDoModelo.Confirmado && a.CopiadoAoAcervoEm is null))
        {
            await acervo.CopiarAsync(arquivo, cancellationToken).ConfigureAwait(false);
            await modelos.MarcarCopiadoAoAcervoAsync(arquivo.Id, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
    }
}

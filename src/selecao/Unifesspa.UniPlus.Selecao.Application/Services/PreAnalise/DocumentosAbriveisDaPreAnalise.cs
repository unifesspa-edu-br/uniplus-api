namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>
/// Os documentos que a conclusão registra como lidos: os entregues que quem avalia podia abrir, com ou sem pedido de reenvio. O
/// documento dispensado sem acesso tem arquivo, mas não foi lido.
/// </summary>
internal static class DocumentosAbriveisDaPreAnalise
{
    internal static IReadOnlyList<DocumentoLidoNaPreAnalise> De(IReadOnlyList<DocumentoDoCadastro> documentos) =>
        [.. documentos
            .Where(static documento => documento is { AcessoPermitido: true, Arquivos.Count: > 0 })
            .Select(static documento => new DocumentoLidoNaPreAnalise(Guid.CreateVersion7(), documento.Exigencia.Id,
                documento.OcorrenciaId, documento.Comprovante!.Id,
                ArquivosAnalisados.De([.. documento.Arquivos.Select(static arquivo => arquivo.HashSha256)])))];
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// As recusas do recurso contra a análise documental que não anexa de novo um documento não aceito. A lista é a mesma que a tela
/// mostra e que o envio do arquivo aceita.
/// </summary>
public sealed class ConferenciaDosDocumentosNaoAceitos(DocumentosAReenviarDaPessoa aReenviar, IntegrantesDaFamiliaNaChamada integrantes)
{
    internal async Task<IReadOnlyList<FieldError>> RecusasAsync(
        PedidoDeRecurso pedido, IReadOnlyCollection<DecisaoContestada> aceitas, CancellationToken cancellationToken)
    {
        if (!pedido.Envio.Decisoes.Any(decisao => decisao.TipoDeDecisao == TipoMotivoDeDecisao.AnaliseDocumental && aceitas.Contains(decisao)))
        {
            return [];
        }

        DocumentosRecusados faltam = await FaltamAsync(pedido, cancellationToken).ConfigureAwait(false);
        // A mensagem de recusa não deve conter o nome da pessoa.
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes
            .TitulosDosAsync(pedido.Situacao.Resultado, pedido.Inscricao.Id, faltam, VisaoDoComprovante.Unidade, cancellationToken).ConfigureAwait(false);

        return RecusasDoRecursoApresentado.DosDocumentosNaoAnexados([.. faltam.Documentos.Select(recusado =>
            (recusado.Documento, IntegrantesDaFamiliaNaChamada.TituloDoDocumento(recusado, titulos)))]);
    }

    private async Task<DocumentosRecusados> FaltamAsync(PedidoDeRecurso pedido, CancellationToken cancellationToken)
    {
        DocumentosRecusados recusados = await aReenviar
            .ListarAsync(pedido.Situacao.Resultado, pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<(Guid, string?)> anexados = pedido.Arquivos.Anexados();

        return recusados with
        {
            Documentos = [.. recusados.Documentos.Where(recusado => !anexados.Contains((recusado.Documento.ExigenciaId, recusado.Documento.OcorrenciaId)))],
        };
    }
}

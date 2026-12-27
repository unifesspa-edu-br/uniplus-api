namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava, junto da versão do recurso que contesta a análise documental, quais dos arquivos dela reenviam documento não aceito e
/// que banca os reexamina. Sem essa contestação o documento fica só com o recurso, para quem o julga.
/// </summary>
public sealed class RegistroDosDocumentosReenviados(DocumentosAReenviarDaPessoa aReenviar, IRecursosApresentados recursos)
{
    internal async Task RegistrarAsync(PedidoDeRecurso pedido, VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        pedido.Arquivos.RegistrarApresentacao(versao);
        if (versao.Conteudo.Documentos.Count == 0
            || !pedido.Envio.Decisoes.Any(static decisao => decisao.TipoDeDecisao == TipoMotivoDeDecisao.AnaliseDocumental))
        {
            return;
        }

        DocumentosRecusados recusados = await aReenviar
            .ListarAsync(pedido.Situacao.Resultado, pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        recursos.AdicionarReenviados(Reenviados(versao, recusados));
    }

    private static IReadOnlyList<DocumentoReenviadoNoRecurso> Reenviados(VersaoDoRecurso versao, DocumentosRecusados recusados) =>
    [
        .. from anexo in versao.Conteudo.Documentos
           join recusado in recusados.Documentos
               on (anexo.ExigenciaId, anexo.OcorrenciaId) equals (recusado.Documento.ExigenciaId, recusado.Documento.OcorrenciaId)
           from origem in recusado.Origens
           select DocumentoReenviadoNoRecurso.De(versao.Id, anexo, origem.ItemDoParecerId, origem.BancaId),
    ];
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Acrescenta à conferência do resultado o último documento da lista da chamada, quando já foi pedido, e se a conta pode abrir os arquivos dele.</summary>
public sealed class ComplementoDaConferenciaDaChamada(
    IDocumentosDoResultadoRepository documentos, ConsultaDaListaDaChamada consulta, AcessoAosArquivosDoResultado acesso)
{
    internal async Task<ConferenciaDoResultadoPreliminarDto> CompletarAsync(
        ChamadaLocalizada chamada, ConferenciaDoResultadoPreliminarDto resposta, CancellationToken cancellationToken)
    {
        Guid processo = chamada.Origem.ProcessoId;
        bool podeAbrir = await acesso.PodeAbrirAsync(chamada.Origem.Fase, processo, cancellationToken).ConfigureAwait(false);
        DocumentoDoResultado? documento = await documentos.ObterUltimoDaChamadaAsync(
            processo, chamada.Chamada.ChamadaId, chamada.Item.Identidade.Chave, cancellationToken).ConfigureAwait(false);
        ConferenciaDoResultadoPreliminarDto comAbertura = resposta with { ContaPodeAbrirArquivos = podeAbrir };
        return documento is null
            ? comAbertura
            : comAbertura with { Lista = await consulta.ProjetarAsync(chamada, documento, resposta.SemEnvio > 0, cancellationToken).ConfigureAwait(false) };
    }
}

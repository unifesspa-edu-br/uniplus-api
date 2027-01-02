namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Acrescenta à conferência do resultado o último documento da lista da chamada, quando já foi pedido, o que nele impede publicar, se a conta
/// pode abrir os arquivos dele e o que há da publicação.
/// </summary>
public sealed class ComplementoDaConferenciaDaChamada(
    IDocumentosDoResultadoRepository documentos, ConsultaDaListaDaChamada consulta, AcessoAosArquivosDoResultado acesso,
    ConferenciaDaListaDaChamada conferencia, PublicacaoNaConferenciaDaChamada publicacao)
{
    internal async Task<ConferenciaDoResultadoPreliminarDto> CompletarAsync(ChamadaLocalizada chamada, CiclosDosItensDoEdital ciclos,
        ConferenciaDoResultadoPreliminarDto resposta, bool confereALista, CancellationToken cancellationToken)
    {
        Guid processo = chamada.Origem.ProcessoId;
        bool podeAbrir = await acesso.PodeAbrirAsync(chamada.Origem.Fase, processo, cancellationToken).ConfigureAwait(false);
        DocumentoDoResultado? documento = await documentos.ObterUltimoDaChamadaAsync(
            processo, chamada.Chamada.ChamadaId, chamada.Item.Identidade.Chave, cancellationToken).ConfigureAwait(false);
        ConferenciaDoResultadoPreliminarDto comAbertura = resposta with { ContaPodeAbrirArquivos = podeAbrir };
        if (confereALista)
            comAbertura = await ComOsImpedimentosAsync(comAbertura, documento, chamada.Origem.Instante, cancellationToken).ConfigureAwait(false);
        ConferenciaDoResultadoPreliminarDto comALista = await ComOUltimoDocumentoAsync(chamada, comAbertura, documento, cancellationToken)
            .ConfigureAwait(false);
        return await publicacao.AcrescentarAsync(chamada, ciclos, comALista, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConferenciaDoResultadoPreliminarDto> ComOUltimoDocumentoAsync(ChamadaLocalizada chamada,
        ConferenciaDoResultadoPreliminarDto resposta, DocumentoDoResultado? documento, CancellationToken cancellationToken) =>
        documento is null
            ? resposta
            : resposta with { Lista = await consulta.ProjetarAsync(chamada, documento, resposta.SemEnvio > 0, cancellationToken).ConfigureAwait(false) };

    private async Task<ConferenciaDoResultadoPreliminarDto> ComOsImpedimentosAsync(ConferenciaDoResultadoPreliminarDto resposta,
        DocumentoDoResultado? documento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<DomainError> daLista = await conferencia.ImpedimentosAsync(documento, instante, cancellationToken).ConfigureAwait(false);
        return resposta with
        {
            Impedimentos = [.. resposta.Impedimentos, .. daLista.Select(static recusa => new ImpedimentoDoResultadoDto(recusa.Code, recusa.Message))],
        };
    }
}

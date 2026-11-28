namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Publicacao;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

/// <summary>
/// A versão corrente que a retificação sucede, lida depois da espera pelo bloqueio do processo. A versão de configuração é
/// agregado próprio (ADR-0104), e a leitura a entrega à retificação com o <c>If-Match</c> do pedido, o motivo e o que o codec
/// leu dela. O estado, o motivo obrigatório e o <c>If-Match</c> são conferidos pelo congelamento, nessa ordem.
/// </summary>
public sealed class LeituraDaBaseDaRetificacao(
    IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs)
{
    // A ausência de versão corrente é uma transição inválida, e o processo sem versão não tem o que o If-Match compare. O motivo é o
    // do pedido, normalizado uma vez só (Trim e NFC): o bloco 'retificacao' do envelope e o motivo do ato têm de guardar o
    // mesmo valor, e o Postgres não normaliza texto.
    internal async Task<Result<BaseDaRetificacao>> DaVersaoPublicadaAsync(
        ProcessoSeletivo processo, string? motivoDoPedido, PrecondicaoIfMatch precondicao, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versaoAtual = await processos.ObterVersaoAtualAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        if (versaoAtual is null)
        {
            return Result<BaseDaRetificacao>.Failure(new DomainError(
                "ProcessoSeletivo.TransicaoInvalida",
                $"Só é possível retificar um processo publicado — situação atual: {processo.Situacao.Rotulo()}."));
        }

        string motivo = HashCanonicalComputer.NormalizeNfc((motivoDoPedido ?? string.Empty).Trim());

        return Result<BaseDaRetificacao>.Success(new BaseDaRetificacao(versaoAtual, precondicao, motivo, registroCodecs.Reidratar(versaoAtual)));
    }
}

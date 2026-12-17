namespace Unifesspa.UniPlus.Authorization.Abstractions;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// Grava, na trilha restrita de acesso, as entradas da consulta de conta pelo CPF: a de início, antes de a busca ser
/// enviada ao emissor, e a final, com o desfecho, antes de a resposta sair. As duas são da mesma execução do servidor e
/// têm chaves de deduplicação distintas. Só a busca que chega ao emissor grava a entrada de início; a recusa anterior à
/// busca grava apenas a final.
/// </summary>
/// <remarks>
/// O registro é o da decisão de acesso, avaliada sem gravar, acrescido dos dados da consulta. Nenhuma das entradas leva o
/// CPF, o índice dele, o nome nem o identificador da conta procurada. Quem não consegue gravar lança
/// <see cref="RegistroDeAcessoNaoGravadoException"/>, e a requisição responde 503 sem dado da conta.
/// </remarks>
public interface IRegistroDaConsultaDeConta
{
    /// <summary>
    /// Grava a entrada de início, que identifica a execução sem desfecho confirmado. Só vale para a decisão permitida.
    /// </summary>
    /// <param name="decisao">O registro da decisão de acesso permitida, avaliada sem gravar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">A entrada não foi confirmada; nada ficou gravado.</exception>
    Task RegistrarInicioAsync(RegistroDecisaoAcesso decisao, CancellationToken cancellationToken);

    /// <summary>Grava a entrada final, com a situação da busca.</summary>
    /// <param name="decisao">O registro da decisão de acesso, avaliada sem gravar.</param>
    /// <param name="situacao">O que a busca concluiu; a decisão negada só admite a busca não executada.</param>
    /// <param name="bancaSolicitadaId">A banca do endereço, só quando o lugar dela não se resolveu e o registro ficou sem banca.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">A entrada não foi confirmada; nada ficou gravado.</exception>
    Task RegistrarFinalAsync(
        RegistroDecisaoAcesso decisao,
        SituacaoDaBuscaDeConta situacao,
        Guid? bancaSolicitadaId,
        CancellationToken cancellationToken);
}

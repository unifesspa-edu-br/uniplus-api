namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Diz, a quem conduz a banca e abre o cadastro, o que a devolução recusaria agora pela situação dele. Lê sem bloqueios, pelas mesmas
/// regras da devolução, e não grava nada: quem decide é a devolução.
/// </summary>
public sealed class ImpedimentosDaDevolucao(ConferenciaDaDevolucao conferencia, TimeProvider relogio)
{
    /// <summary>
    /// Sem erro e com o valor nulo quando quem lê não conduz a banca ou quando o cadastro é decidido por votação: nos dois casos não há
    /// devolução a pedir.
    /// </summary>
    internal async Task<Result<IReadOnlyList<ImpedimentoDaDevolucaoDto>?>> ListarAsync(AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor,
        CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        if (!leitor.Conduz || leitor.DecidePorVotacao(cadastro.Encaminhamento))
        {
            return Result<IReadOnlyList<ImpedimentoDaDevolucaoDto>?>.Success(null);
        }

        Result<SituacaoParaADevolucao> situacao = await conferencia
            .LerSituacaoAsync(ato, cadastro.Encaminhamento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return situacao.IsFailure
            ? Result<IReadOnlyList<ImpedimentoDaDevolucaoDto>?>.Failure(situacao.Error!)
            : Result<IReadOnlyList<ImpedimentoDaDevolucaoDto>?>.Success([.. situacao.Value!.Recusas(cadastro.Avaliacao)
                .Select(static recusa => new ImpedimentoDaDevolucaoDto(recusa.Code, recusa.Message))]);
    }
}

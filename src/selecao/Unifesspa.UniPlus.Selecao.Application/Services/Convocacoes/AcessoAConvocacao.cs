namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>
/// As convocações de quem chama no processo seletivo. A inscrição é a do dono do token e não pode estar cancelada, e
/// essa conferência vem antes de qualquer leitura de convocação.
/// </summary>
public sealed class AcessoAConvocacao(
    InscricaoAtivaDoCandidato inscricoes,
    IConvocacaoReader convocacoes,
    IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs)
{
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="userContext">O token de quem chama.</param>
    /// <param name="acao">O que a pessoa tenta fazer, para a recusa de quem chega sem CPF orientar.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    public async Task<Result<ConvocacoesDaPessoa>> ListarAsync(
        Guid processoSeletivoId, IUserContext userContext, string acao, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await InscricaoAsync(processoSeletivoId, userContext, acao, cancellationToken).ConfigureAwait(false);
        if (inscricao.IsFailure)
        {
            return Result<ConvocacoesDaPessoa>.Failure(inscricao.Error!);
        }

        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(inscricao.Value!.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<VersaoConfiguracao> versoes = daInscricao.Count == 0
            ? [] : await processos.ObterVersoesAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return ComFormularios(inscricao.Value!,
            daInscricao.Where(c => c.ProcessoSeletivoId == processoSeletivoId), new VersoesDoProcessoLidas(versoes, registroCodecs));
    }

    private async Task<Result<Inscricao>> InscricaoAsync(
        Guid processoSeletivoId, IUserContext userContext, string acao, CancellationToken cancellationToken)
    {
        Result<Inscricao> inscricao = await inscricoes.ObterAsync(processoSeletivoId, userContext, acao, cancellationToken).ConfigureAwait(false);
        return inscricao.IsSuccess && inscricao.Value!.ConferirNaoCancelada() is { } cancelada
            ? Result<Inscricao>.Failure(cancelada)
            : inscricao;
    }

    private static Result<ConvocacoesDaPessoa> ComFormularios(
        Inscricao inscricao, IEnumerable<ConvocacaoView> doProcesso, VersoesDoProcessoLidas versoes)
    {
        List<ConvocacaoDaPessoa> convocacoesDaPessoa = [];
        foreach (ConvocacaoView convocacao in doProcesso)
        {
            Result<ConvocacaoDaPessoa> daPessoa = FormulariosDaConvocacao.De(convocacao, versoes);
            if (daPessoa.IsFailure)
            {
                return Result<ConvocacoesDaPessoa>.Failure(daPessoa.Error!);
            }

            convocacoesDaPessoa.Add(daPessoa.Value!);
        }

        return Result<ConvocacoesDaPessoa>.Success(new ConvocacoesDaPessoa(inscricao, convocacoesDaPessoa));
    }
}

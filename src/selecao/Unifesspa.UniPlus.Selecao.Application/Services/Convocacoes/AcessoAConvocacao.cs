namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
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
        ConvocacaoView[] doProcesso = [.. daInscricao.Where(c => c.ProcessoSeletivoId == processoSeletivoId)];
        return doProcesso.Length == 0
            ? Result<ConvocacoesDaPessoa>.Success(new ConvocacoesDaPessoa(inscricao.Value!, []))
            : ComFormularios(inscricao.Value!, doProcesso, await VersoesDoProcessoLidas
                .DoProcessoAsync(processos, registroCodecs, processoSeletivoId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Um formulário que uma convocação de quem chama pede.</summary>
    public async Task<Result<FormularioDeUmaConvocacao>> ObterFormularioAsync(
        Guid processoSeletivoId, FormularioPedido pedido, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        Result<ConvocacoesDaPessoa> daPessoa = await ListarAsync(processoSeletivoId, userContext, "abrir o formulário da convocação", cancellationToken)
            .ConfigureAwait(false);
        return daPessoa.IsFailure
            ? Result<FormularioDeUmaConvocacao>.Failure(daPessoa.Error!)
            : Localizar(daPessoa.Value!, pedido);
    }

    private static Result<FormularioDeUmaConvocacao> Localizar(ConvocacoesDaPessoa daPessoa, FormularioPedido pedido)
    {
        if (daPessoa.Convocacoes.FirstOrDefault(c => c.Convocacao.Id == pedido.ConvocacaoId) is not { } convocacao)
        {
            return Result<FormularioDeUmaConvocacao>.Failure(new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada, "Esta convocação não é da sua inscrição neste processo seletivo."));
        }

        return convocacao.Formularios.FirstOrDefault(f => f.Formulario.Codigo.Valor == pedido.FormularioCodigo) is { } formulario
            ? Result<FormularioDeUmaConvocacao>.Success(new FormularioDeUmaConvocacao(daPessoa.Inscricao, convocacao, formulario))
            : Result<FormularioDeUmaConvocacao>.Failure(new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.FormularioNaoEncontrado, "A convocação não pede este formulário."));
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

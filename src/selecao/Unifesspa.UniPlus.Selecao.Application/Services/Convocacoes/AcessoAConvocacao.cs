namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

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
    IRegistroCodecsEnvelope registroCodecs,
    IConsultasDeVinculoRepository vinculos)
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

    /// <summary>Uma convocação de quem chama.</summary>
    /// <param name="processoSeletivoId">O processo seletivo.</param>
    /// <param name="convocacaoId">A convocação pedida.</param>
    /// <param name="userContext">O token de quem chama.</param>
    /// <param name="acao">O que a pessoa tenta fazer, para a recusa de quem chega sem CPF orientar.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    public async Task<Result<ConvocacaoDeQuemChama>> ObterConvocacaoAsync(
        Guid processoSeletivoId, Guid convocacaoId, IUserContext userContext, string acao, CancellationToken cancellationToken)
    {
        Result<ConvocacoesDaPessoa> daPessoa = await ListarAsync(processoSeletivoId, userContext, acao, cancellationToken).ConfigureAwait(false);
        if (daPessoa.IsFailure)
        {
            return Result<ConvocacaoDeQuemChama>.Failure(daPessoa.Error!);
        }

        return daPessoa.Value!.Convocacoes.FirstOrDefault(c => c.Convocacao.Id == convocacaoId) is { } convocacao
            ? Result<ConvocacaoDeQuemChama>.Success(new ConvocacaoDeQuemChama(daPessoa.Value.Inscricao, convocacao))
            : Result<ConvocacaoDeQuemChama>.Failure(new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada, "Esta convocação não é da sua inscrição neste processo seletivo."));
    }

    /// <summary>
    /// Um formulário que uma convocação de quem chama pede, com a verificação guardada do vínculo quando algum documento dele
    /// depende dela.
    /// </summary>
    public async Task<Result<FormularioDeUmaConvocacao>> ObterFormularioAsync(
        Guid processoSeletivoId, FormularioPedido pedido, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        Result<ConvocacaoDeQuemChama> convocacao = await ObterConvocacaoAsync(
            processoSeletivoId, pedido.ConvocacaoId, userContext, "abrir o formulário da convocação", cancellationToken).ConfigureAwait(false);
        if (convocacao.IsFailure)
        {
            return Result<FormularioDeUmaConvocacao>.Failure(convocacao.Error!);
        }

        return convocacao.Value!.Convocacao.Formularios.FirstOrDefault(f => f.Formulario.Codigo.Valor == pedido.FormularioCodigo) is { } formulario
            ? Result<FormularioDeUmaConvocacao>.Success(await ComOVinculoAsync(convocacao.Value, formulario, cancellationToken).ConfigureAwait(false))
            : Result<FormularioDeUmaConvocacao>.Failure(new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.FormularioNaoEncontrado, "A convocação não pede este formulário."));
    }

    private async Task<FormularioDeUmaConvocacao> ComOVinculoAsync(
        ConvocacaoDeQuemChama pedido, FormularioDaChamada formulario, CancellationToken cancellationToken)
    {
        FormularioDeUmaConvocacao aberto = new(pedido.Inscricao, pedido.Convocacao, formulario);
        if (!pedido.Convocacao.Versao.QueDependemDoVinculo(pedido.Convocacao.Formularios).Contains(formulario))
        {
            return aberto;
        }

        IReadOnlyDictionary<Guid, VinculoVerificado> guardado = await vinculos
            .ObterAsync(pedido.Convocacao.Chamada, [pedido.Inscricao.Id], cancellationToken).ConfigureAwait(false);
        return aberto with { Vinculo = new(SeAplica: true, guardado.GetValueOrDefault(pedido.Inscricao.Id)) };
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

namespace Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Errors;
using Unifesspa.UniPlus.Publicacoes.Domain.Interfaces;
using Unifesspa.UniPlus.Publicacoes.Domain.ValueObjects;

/// <summary>
/// Handler do <see cref="AtualizarTipoAtoPublicadoCommand"/>. Confere a declaração e busca o tipo, e soma na
/// mesma resposta, nesta ordem: as recusas da declaração, o código alterado e a vigência sobreposta. Cada
/// conferência só deixa de rodar quando o dado de que depende foi recusado. Com a declaração recusada, o
/// tipo inexistente não é anunciado: a validação vence a inexistência. A sobreposição só é consultada
/// quando a vigência mudou — alterar o nome ou os atributos de consequência não pode criar conflito.
/// </summary>
public static class AtualizarTipoAtoPublicadoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoAtoPublicadoCommand command,
        ITipoAtoPublicadoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        DeclaracaoDoTipoAtoPublicado declaracao = command.Declaracao();
        List<FieldError> recusas = [.. TipoAtoPublicado.ValidarDeclaracao(declaracao).Errors];
        TipoAtoPublicado? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        return tipo is null
            ? SemTipo(recusas)
            : await Atualizar(declaracao, tipo, recusas, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result SemTipo(List<FieldError> recusasDaDeclaracao) =>
        recusasDaDeclaracao.Count > 0
            ? Result.ValidationFailure(recusasDaDeclaracao)
            : Result.Failure(NaoEncontradoErro());

    private static async Task SomarRecusasDoTipo(
        DeclaracaoDoTipoAtoPublicado declaracao, TipoAtoPublicado tipo, List<FieldError> recusas,
        ITipoAtoPublicadoRepository repository, CancellationToken cancellationToken)
    {
        if (TipoAtoPublicado.CodigoAceito(recusas) && tipo.ConferirCodigoInalterado(declaracao.Codigo) is { } codigo)
        {
            recusas.Add(codigo);
        }

        if (await ConferirSobreposicao(declaracao, tipo, recusas, repository, cancellationToken).ConfigureAwait(false)
            is { } sobreposicao)
        {
            recusas.Add(sobreposicao);
        }
    }

    // A consulta usa o código gravado no tipo, e não o informado: não depende da recusa de código alterado.
    private static async Task<FieldError?> ConferirSobreposicao(
        DeclaracaoDoTipoAtoPublicado declaracao, TipoAtoPublicado tipo, List<FieldError> recusas,
        ITipoAtoPublicadoRepository repository, CancellationToken cancellationToken)
    {
        if (TipoAtoPublicado.JanelaAceita(declaracao, recusas) is not { } janela || !JanelaMudou(tipo, janela))
        {
            return null;
        }

        return await ConferenciaDaSobreposicaoDoTipoAtoPublicado.ConferirAsync(
            repository, tipo.Codigo, janela, tipo.Id, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> Atualizar(
        DeclaracaoDoTipoAtoPublicado declaracao, TipoAtoPublicado tipo, List<FieldError> recusas,
        ITipoAtoPublicadoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await SomarRecusasDoTipo(declaracao, tipo, recusas, repository, cancellationToken).ConfigureAwait(false);
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result atualizacao = tipo.Atualizar(declaracao);
        return atualizacao.IsFailure
            ? atualizacao
            : await Salvar(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> Salvar(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ExclusionConstraintViolation.GetViolatedConstraint(ex) is { } constraint
            && ExclusionConstraintViolation.IsVigenciaConflict(constraint))
        {
            return DescartarAlteracoesComConflito(unitOfWork);
        }

        return Result.Success();
    }

    // O outbox salva novamente após o retorno; descartar evita repetir o conflito fora do catch.
    private static Result DescartarAlteracoesComConflito(IUnitOfWork unitOfWork)
    {
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result.ValidationFailure([TipoAtoPublicado.RecusaDeVigenciaSobreposta()]);
    }

    private static bool JanelaMudou(TipoAtoPublicado tipo, (DateOnly Inicio, DateOnly? Fim) janela) =>
        tipo.VigenciaInicio != janela.Inicio || tipo.VigenciaFim != janela.Fim;

    private static DomainError NaoEncontradoErro() =>
        new(TipoAtoPublicadoErrorCodes.NaoEncontrado, "Tipo de ato não encontrado.");
}

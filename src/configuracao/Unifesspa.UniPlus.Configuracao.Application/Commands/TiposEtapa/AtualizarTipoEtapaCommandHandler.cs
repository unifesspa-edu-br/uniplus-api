namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposEtapa;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarTipoEtapaCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoEtapaCommand command,
        ITipoEtapaRepository repository,
        ITipoConceitoRepository conceitos,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(conceitos);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<IReadOnlyList<TipoConceito>> admitidos = await ConferirCampos(command, conceitos, cancellationToken).ConfigureAwait(false);
        TipoEtapa? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (tipo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(admitidos.Errors, new DomainError(TipoEtapaErrorCodes.NaoEncontrado, "Tipo de etapa não encontrado."));
        }

        return await AtualizarExistenteAsync(tipo, command, admitidos, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        TipoEtapa tipo, AtualizarTipoEtapaCommand command, Result<IReadOnlyList<TipoConceito>> admitidos,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        AvaliacaoDasEtapasInput avaliacao = command.Avaliacao ?? AvaliacaoDasEtapasInput.Ausente;
        FieldError[] erros = [.. admitidos.Errors, .. CaminhoDaAvaliacao.Aplicar(tipo.ViolacoesDaOrigemDaNota(avaliacao.AdmitePontuacao, avaliacao.ExigeCorrecaoIndependente))];
        return erros.Length > 0
            ? Result.ValidationFailure(erros)
            : await Aplicar(tipo, command, admitidos.Value!, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Os conceitos resolvidos, ou todas as violações dos campos e dos conceitos no mesmo lote.
    private static async Task<Result<IReadOnlyList<TipoConceito>>> ConferirCampos(
        AtualizarTipoEtapaCommand command, ITipoConceitoRepository conceitos, CancellationToken cancellationToken)
    {
        AvaliacaoDasEtapasInput avaliacao = command.Avaliacao ?? AvaliacaoDasEtapasInput.Ausente;
        Result<CamposEditaveisDoTipoDeEtapa> campos = TipoEtapa.ValidarCamposEditaveis(
            command.Nome, command.Descricao, avaliacao.AdmitePontuacao, avaliacao.AdmiteEliminacao, avaliacao.ExigeCorrecaoIndependente, avaliacao.AdmiteConferencia);
        Result<IReadOnlyList<TipoConceito>> admitidos = await ResolucaoDosConceitosAdmitidos
            .Resolver(avaliacao.ConceitosAdmitidos, conceitos, cancellationToken).ConfigureAwait(false);
        FieldError[] erros = CaminhoDaAvaliacao.Aplicar([.. campos.Errors, .. admitidos.Errors, .. ViolacoesDosConceitos(avaliacao, admitidos)]);
        return erros.Length > 0 ? Result<IReadOnlyList<TipoConceito>>.ValidationFailure(erros) : admitidos;
    }

    private static IReadOnlyList<FieldError> ViolacoesDosConceitos(
        AvaliacaoDasEtapasInput avaliacao, Result<IReadOnlyList<TipoConceito>> admitidos) =>
        admitidos.IsSuccess ? TipoEtapa.ViolacoesDaCorrecaoSemConceito(avaliacao.ExigeCorrecaoIndependente, admitidos.Value!) : [];

    private static async Task<Result> Aplicar(
        TipoEtapa tipo,
        AtualizarTipoEtapaCommand command,
        IReadOnlyList<TipoConceito> admitidos,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        AvaliacaoDasEtapasInput avaliacao = command.Avaliacao ?? AvaliacaoDasEtapasInput.Ausente;
        Result atualizar = tipo.Atualizar(
            command.Nome, command.Descricao, avaliacao.AdmitePontuacao, avaliacao.AdmiteEliminacao, avaliacao.ExigeCorrecaoIndependente, avaliacao.AdmiteConferencia);
        if (atualizar.IsFailure)
        {
            return Result.ValidationFailure(CaminhoDaAvaliacao.Aplicar(atualizar.Errors));
        }

        tipo.SubstituirConceitosAdmitidos(admitidos);
        return await Salvar(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Endpoint com [RequiresIdempotencyKey]: o conflito do xmin não propaga (ADR-0119). O descarte
    // impede que o SaveChangesAsync do outbox reencontre a substituição da junção depois do retorno.
    private static async Task<Result> Salvar(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || ColisaoDeSubstituicaoConcorrente.Ocorreu(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                TipoEtapaErrorCodes.ConflitoDeConcorrencia,
                "Este tipo de etapa foi alterado concorrentemente. Tente novamente."));
        }
    }
}

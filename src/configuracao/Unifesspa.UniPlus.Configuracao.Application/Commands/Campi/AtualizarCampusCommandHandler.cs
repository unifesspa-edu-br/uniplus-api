namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;

/// <remarks>
/// Ordem das conferências: campos e endereço (sem repositório) → existência do campus →
/// unicidade da sigla → alteração → gravação. A corrida entre duas gravações da mesma sigla
/// é fechada pelo índice único do banco e devolve a mesma recusa da consulta prévia.
/// </remarks>
public static class AtualizarCampusCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarCampusCommand command, ICampusRepository repository, IUnitOfWork unitOfWork, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset agora = timeProvider.GetUtcNow();
        Result validacao = Validar(command, agora);

        return await AtualizarAsync(command, validacao, repository, unitOfWork, agora, cancellationToken).ConfigureAwait(false);
    }

    private static Result Validar(AtualizarCampusCommand command, DateTimeOffset agora)
    {
        (IReadOnlyList<FieldError> enderecoErros, ReferenciaEnderecoGeo? endereco) =
            EnderecoGeoInputMapping.Resolver(command.Endereco, existente: null, agora);

        Result campos = Campus.ValidarAtualizacao(
            command.Sigla, command.Nome, command.CidadeCodigoIbge, command.CidadeNome, command.CidadeUf,
            enderecoErros.Count == 0 ? endereco : null, command.CodigoEmec);

        return enderecoErros.Count == 0
            ? campos
            : Result.ValidationFailure([.. campos.Errors, .. enderecoErros]);
    }

    private static async Task<Result> AtualizarAsync(
        AtualizarCampusCommand command,
        Result validacao, ICampusRepository repository,
        IUnitOfWork unitOfWork, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Campus? campus = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (campus is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(validacao.Errors, new DomainError(CampusErrorCodes.NaoEncontrado, "Campus não encontrado."));
        }

        return await GravarAsync(command, campus, validacao.Errors, repository, unitOfWork, agora, cancellationToken).ConfigureAwait(false);
    }

    // O Wolverine grava o que estiver rastreado mesmo quando o handler devolve falha; por isso
    // o agregado só é alterado depois de confirmar a unicidade da sigla.
    private static async Task<Result> GravarAsync(
        AtualizarCampusCommand command,
        Campus campus, IReadOnlyList<FieldError> campos,
        ICampusRepository repository,
        IUnitOfWork unitOfWork,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [.. campos];
        if (!campos.Any(erro => erro.Field == "sigla")
            && await SiglaEmUsoAsync(command, campus, repository, cancellationToken).ConfigureAwait(false))
            recusas.Add(RecusasDoCampus.SiglaJaExiste());
        if (recusas.Count > 0)
            return Result.ValidationFailure(recusas);

        Aplicar(command, campus, agora);

        return await GravacaoDoCadastro.SalvarOuDevolverRecusaAsync(unitOfWork, UniqueConstraintViolation.RecusaDoIndiceViolado, cancellationToken).ConfigureAwait(false) is { } recusa
            ? Result.ValidationFailure([recusa])
            : Result.Success();
    }

    // Consulta com a sigla já normalizada, como Atualizar a gravará, e só quando ela muda.
    private static async Task<bool> SiglaEmUsoAsync(
        AtualizarCampusCommand command, Campus campus, ICampusRepository repository, CancellationToken cancellationToken)
    {
        string siglaNormalizada = command.Sigla!.Trim().ToUpperInvariant();

        return !string.Equals(campus.Sigla, siglaNormalizada, StringComparison.OrdinalIgnoreCase)
            && await repository.SiglaExisteEntreLivosAsync(siglaNormalizada, command.Id, cancellationToken).ConfigureAwait(false);
    }

    // A origem e o instante da cidade só são recarimbados quando a cidade muda; a comparação
    // usa os valores antigos, por isso vem antes de Atualizar alterar o agregado.
    private static void Aplicar(AtualizarCampusCommand command, Campus campus, DateTimeOffset agora)
    {
        bool cidadeMudou = CidadeReferenciaMudou(command, campus);
        (_, ReferenciaEnderecoGeo? endereco) =
            EnderecoGeoInputMapping.Resolver(command.Endereco, campus.Endereco, agora);

        campus.Atualizar(
            command.Sigla,
            command.Nome,
            command.CidadeCodigoIbge,
            command.CidadeNome,
            command.CidadeUf,
            cidadeMudou ? ReferenciaCidadeGeo.OrigemGeoApi : campus.CidadeOrigem,
            cidadeMudou ? agora : campus.CidadeDisplayAtualizadoEm,
            endereco,
            command.CodigoEmec);
    }

    // Null-safe de propósito: cidade nula ainda precisa chegar a Atualizar para virar a
    // violação "obrigatório" do domínio, sem estourar NullReferenceException aqui.
    private static bool CidadeReferenciaMudou(AtualizarCampusCommand command, Campus campus) =>
        !string.Equals(command.CidadeCodigoIbge?.Trim(), campus.CidadeCodigoIbge, StringComparison.Ordinal)
        || !string.Equals(command.CidadeNome?.Trim(), campus.CidadeNome, StringComparison.Ordinal)
        || !string.Equals(command.CidadeUf?.Trim(), campus.CidadeUf, StringComparison.OrdinalIgnoreCase);
}

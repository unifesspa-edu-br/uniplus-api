namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A gravação do cadastro de tipos de documento: confere a categoria entre as vivas do cadastro e o código entre os
/// tipos vivos, e grava traduzindo as corridas em recusa. A categoria é código de outro cadastro, sem chave estrangeira:
/// quem responde pela existência é esta gravação, não o agregado nem o banco. A violação do índice único parcial do
/// código, entre a conferência e a gravação, responde como código já existente, com o descarte das alterações para o
/// Wolverine não gravar de novo fora da captura (ADR-0119).
/// </summary>
public sealed class GravacaoDoTipoDocumento(
    ITipoDocumentoRepository tipos,
    ICategoriaDocumentoRepository categorias,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<Guid>> IncluirAsync(TipoDocumento tipo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        Result cadastro = await ConferirCadastroAsync(tipo.Codigo, tipo.Categoria, anterior: null, cancellationToken)
            .ConfigureAwait(false);
        if (cadastro.IsFailure)
        {
            return Result<Guid>.ValidationFailure(cadastro.Errors);
        }

        await tipos.AdicionarAsync(tipo, cancellationToken).ConfigureAwait(false);
        Result gravado = await GravarAsync(cancellationToken).ConfigureAwait(false);

        return gravado.IsFailure ? Result<Guid>.ValidationFailure(gravado.Errors) : Result<Guid>.Success(tipo.Id);
    }

    /// <summary>Confere a declaração e as referências antes de alterar o tipo.</summary>
    public async Task<Result> EditarAsync(Guid id, DeclaracaoDoTipoDocumento declaracao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        Result<CamposDoTipoDocumento> campos = TipoDocumento.ValidarDeclaracao(declaracao);
        TipoDocumento? tipo = await tipos.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (tipo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, NaoEncontrado());
        }

        return await AplicarEdicaoAsync(tipo, declaracao, campos.Errors, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> AplicarEdicaoAsync(
        TipoDocumento tipo, DeclaracaoDoTipoDocumento declaracao, IReadOnlyList<FieldError> erros, CancellationToken cancellationToken)
    {
        CodigoTipoDocumento? codigo = erros.Any(e => e.Field == "codigo") ? null : CodigoTipoDocumento.Criar(declaracao.Codigo).Value;
        string? categoria = erros.Any(e => e.Field == "categoria") ? null : declaracao.Categoria;
        Result cadastro = await ConferirCadastroAsync(codigo, categoria, tipo, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. erros, .. cadastro.Errors];
        if (recusas.Length > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result editado = tipo.Atualizar(declaracao);
        return editado.IsFailure ? editado : await GravarAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirCadastroAsync(
        CodigoTipoDocumento? codigo, string? categoria, TipoDocumento? anterior, CancellationToken cancellationToken)
    {
        List<FieldError> erros = [];
        if (await CategoriaInexistenteAsync(categoria, anterior, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new("categoria", CategoriaNaoEncontrada()));
        }

        if (codigo is not null && await tipos.CodigoExisteEntreVivosAsync(codigo, anterior?.Id, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new("codigo", CodigoJaExiste()));
        }

        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    private async Task<bool> CategoriaInexistenteAsync(string? categoria, TipoDocumento? anterior, CancellationToken cancellationToken)
    {
        bool mudou = categoria is not null && (anterior is null || !string.Equals(categoria, anterior.Categoria, StringComparison.Ordinal));
        return mudou && !await categorias.CodigoExisteEntreVivosAsync(categoria!, null, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> GravarAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await MutacaoDoTipo.SalvarAsync(unitOfWork, ConflitoDeConcorrencia(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (UniqueConstraintViolation.GetViolatedConstraint(ex) is { } constraint
            && UniqueConstraintViolation.IsCodigoConflict(constraint))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([new FieldError("codigo", CodigoJaExiste())]);
        }
    }

    private static DomainError CodigoJaExiste() =>
        new(TipoDocumentoErrorCodes.CodigoJaExiste, "Já existe um tipo de documento vivo com o código informado.");

    private static DomainError CategoriaNaoEncontrada() =>
        new(TipoDocumentoErrorCodes.CategoriaNaoEncontrada, "Não existe categoria de documento viva com o código informado.");

    private static DomainError NaoEncontrado() =>
        new(TipoDocumentoErrorCodes.NaoEncontrado, "Tipo de documento não encontrado.");

    private static DomainError ConflitoDeConcorrencia() =>
        new(TipoDocumentoErrorCodes.ConflitoDeConcorrencia, "O tipo de documento foi alterado concorrentemente. Tente novamente.");
}

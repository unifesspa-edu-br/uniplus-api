namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Confere o pedido, as referências e a modalidade antes de gravar a atualização.</summary>
public static class AtualizarModalidadeCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarModalidadeCommand command,
        IModalidadeRepository repository,
        IDadoCandidatoRepository dadoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dadoRepository);
        ArgumentNullException.ThrowIfNull(precedenciaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Modalidade? modalidade = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return await AtualizarAsync(modalidade, command, repository, dadoRepository, precedenciaRepository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarAsync(
        Modalidade? modalidade, AtualizarModalidadeCommand command, IModalidadeRepository repository,
        IDadoCandidatoRepository dadoRepository, IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<PredicadoDnf?> regra = RegraDeAplicabilidadeDaEntrada.Montar(command.RegraDeAplicabilidade);
        DeclaracaoDaModalidade declaracao = command.Declaracao(regra.IsSuccess ? regra.Value : null);
        List<FieldError> recusas = await RecusasDaDeclaracaoAsync(
            modalidade, regra, declaracao, repository, dadoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        if (modalidade is null)
        {
            recusas.Add(new FieldError(null, new DomainError(ModalidadeErrorCodes.NaoEncontrada, "Modalidade de concorrência não encontrada.")));
            return Result.ValidationFailure(recusas);
        }

        Result guarda = modalidade.ConferirEdicaoPermitida(declaracao);
        if (guarda.IsFailure) recusas.AddRange(guarda.Errors);
        return await ConcluirAsync(modalidade, declaracao, recusas, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A regra vigente é lida antes de <see cref="Modalidade.Atualizar"/> trocá-la: é ela que diz quais dados e
    /// valores desativados a regra já citava. A regra montada é conferida contra o catálogo mesmo com outro campo
    /// recusado, pois a conferência só depende dela.
    /// </summary>
    private static async Task<List<FieldError>> RecusasDaDeclaracaoAsync(
        Modalidade? modalidade,
        Result<PredicadoDnf?> regra,
        DeclaracaoDaModalidade declaracao,
        IModalidadeRepository repository,
        IDadoCandidatoRepository dadoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        Result<CamposResolvidosDaModalidade> validada = ValidacaoDosCamposDaModalidade.ValidarCampos(declaracao, modalidade?.Codigo);
        List<FieldError> recusas = RegraDeAplicabilidadeDaEntrada.ComAsRecusasDaMontagem(regra, validada.Errors);
        recusas.AddRange(await ReferenciasDeModalidade.RecusasAsync(declaracao, recusas, repository, cancellationToken).ConfigureAwait(false));
        if (regra.IsSuccess && regra.Value is { } montada)
        {
            recusas.AddRange(await ConferirContraOCatalogoAsync(montada, modalidade, dadoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false));
        }

        return recusas;
    }

    private static async Task<IReadOnlyList<FieldError>> ConferirContraOCatalogoAsync(
        PredicadoDnf regra,
        Modalidade? modalidade,
        IDadoCandidatoRepository dadoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        CatalogoDeDados catalogo = await RegraDeAplicabilidadeDaEntrada
            .CarregarCatalogoAsync(dadoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        return modalidade is null
            ? ConferenciaDaRegraDeAplicabilidade.ConferirSemARegraVigente(regra, catalogo)
            : ConferenciaDaRegraDeAplicabilidade.Conferir(regra, modalidade.RegraDeAplicabilidade, catalogo);
    }

    private static async Task<List<FieldError>> RecusasDoBancoAsync(
        DeclaracaoDaModalidade declaracao, IReadOnlyList<FieldError> recusasDeCampo, Guid id, IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        if (await ConflitosDaModalidade.RecusaDoNomeAsync(declaracao.Nome, recusasDeCampo, id, repository, cancellationToken).ConfigureAwait(false) is { } nome)
        {
            recusas.Add(nome);
        }

        return recusas;
    }

    private static async Task<Result> ConcluirAsync(
        Modalidade modalidade,
        DeclaracaoDaModalidade declaracao,
        List<FieldError> recusas,
        IModalidadeRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        recusas.AddRange(await RecusasDoBancoAsync(declaracao, recusas, modalidade.Id, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count == 0)
        {
            Result atualizada = modalidade.Atualizar(declaracao);
            return atualizada.IsFailure ? atualizada : await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
        }

        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result.ValidationFailure(recusas);
    }

    /// <summary>
    /// Protege a corrida entre a consulta do nome e o UPDATE: o índice único parcial dispara 23505 e vira o mesmo
    /// <c>NomeJaExiste</c> do caminho sem corrida. O filtro do <c>when</c> deixa as demais exceções propagarem.
    /// </summary>
    private static async Task<Result> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (UniqueConstraintViolation.RecusaDoIndiceViolado(ex) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([recusa]);
        }

        return Result.Success();
    }

}

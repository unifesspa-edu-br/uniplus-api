namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Monta as regras a partir da entrada, com as recusas de forma acumuladas por regra (ADR-0125), e
/// só então as confere contra o catálogo inteiro e as precedências entre fases.
/// </summary>
public static class DefinirRegrasPadraoCommandHandler
{
    public static async Task<Result> Handle(
        DefinirRegrasPadraoCommand command,
        IDadoCandidatoRepository repository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(precedenciaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        (IReadOnlyList<RegraPadraoLida> regras, IReadOnlyList<FieldError> recusas) = Montar(command.Regras);
        if (recusas.Count > 0)
        {
            return await ConferirRecusadasAsync(command.Id, regras, recusas, repository, precedenciaRepository, cancellationToken)
                .ConfigureAwait(false);
        }

        return await GravarConferidasAsync(command.Id, [.. regras.Select(static regra => regra.Montada!)],
            repository, precedenciaRepository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ConferirRecusadasAsync(
        Guid id, IReadOnlyList<RegraPadraoLida> regras, IReadOnlyList<FieldError> recusas,
        IDadoCandidatoRepository repository, IPrecedenciaFaseRepository precedenciaRepository, CancellationToken cancellationToken)
    {
        CatalogoDeDados catalogo = await CarregarCatalogoAsync(repository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        DadoCandidato? dado = await repository.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        return dado is null
            ? RecusasDoCadastro.RegistroNaoEncontrado([.. recusas, .. ValidadorRegrasPadrao.ConferirCitacoesDoPedido(null, regras, catalogo)], MutacaoDoDado.NaoEncontrado)
            : Result.ValidationFailure([.. recusas, .. dado.ConferirRegrasPadrao(regras, catalogo).Errors]);
    }

    private static async Task<Result> GravarConferidasAsync(
        Guid id,
        IReadOnlyList<RegraDerivacao> regras,
        IDadoCandidatoRepository repository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        // Duas regravações simultâneas, cada uma sem ciclo contra o catálogo que leu, podiam fechar
        // um ciclo juntas: as escritas de regras padrão são serializadas.
        await repository.TravarRegrasPadraoParaEscritaAsync(cancellationToken).ConfigureAwait(false);
        CatalogoDeDados catalogo = await CarregarCatalogoAsync(repository, precedenciaRepository, cancellationToken).ConfigureAwait(false);

        return await MutacaoDoDado.AplicarAsync(
            id, ValidadorRegrasPadrao.ConferirCitacoesDoPedido(null, RegraPadraoLida.DasGravadas(regras), catalogo),
            dado => dado.DefinirRegrasPadrao(regras, catalogo), repository, unitOfWork, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<CatalogoDeDados> CarregarCatalogoAsync(
        IDadoCandidatoRepository repository, IPrecedenciaFaseRepository precedenciaRepository, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidato> dados = await repository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrecedenciaFase> precedencias = await precedenciaRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);

        return new CatalogoDeDados(dados, precedencias);
    }

    private static (IReadOnlyList<RegraPadraoLida>, IReadOnlyList<FieldError>) Montar(IReadOnlyList<RegraPadraoInput>? entradas) =>
        entradas is null
            ? ([], [new FieldError("regras", new DomainError(CodigosDeValidacao.Obrigatorio,
                "Informe as regras; a lista vazia remove as regras."))])
            : MontarTodas(entradas);

    private static (IReadOnlyList<RegraPadraoLida>, IReadOnlyList<FieldError>) MontarTodas(IReadOnlyList<RegraPadraoInput> entradas)
    {
        List<RegraPadraoLida> regras = [];
        List<FieldError> recusas = [];
        for (int i = 0; i < entradas.Count; i++)
        {
            (RegraPadraoLida regra, IReadOnlyList<FieldError> erros) = MontarRegra(entradas[i]);
            regras.Add(regra);
            recusas.AddRange(erros.Select(erro => erro.NoCaminhoDoItem($"regras[{i}]")));
        }

        return (regras, recusas);
    }

    private static (RegraPadraoLida, IReadOnlyList<FieldError>) MontarRegra(RegraPadraoInput? entrada)
    {
        if (entrada is null)
        {
            return (new(null, null), [new FieldError("", RegraNula())]);
        }

        PredicadoLido predicado = MontagemDoPredicado.Ler(entrada.Quando, RegraNula());
        PredicadoDnf quando = predicado.ParaAConferencia ?? PredicadoDnf.SemClausula;
        Result<RegraDerivacao> regra = entrada.Contribui is null
            ? Result<RegraDerivacao>.Success(RegraDerivacao.CriarBooleana(quando))
            : RegraDerivacao.Criar(quando, entrada.Contribui);
        return (new(quando, regra.Value), [.. regra.Errors,
            .. predicado.Recusas.Select(erro => erro.NoCaminhoDoItem("quando"))]);
    }

    private static DomainError RegraNula() => new(
        DadoCandidatoErrorCodes.RegraPadraoMalformada, "A regra ou uma das suas condições veio nula.");
}

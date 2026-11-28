namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Handler do <see cref="AtualizarModalidadeCommand"/>. A ordem das conferências:
/// 1) busca a modalidade por Id, e a ausente devolve 404 na hora, antes de olhar o corpo;
/// 2) a guarda do catálogo legal fixo (<see cref="Modalidade.ConferirEdicaoPermitida"/>): quando decide, devolve só
/// ela, porque a estrutura inteira é recusada e as demais recusas não se aplicam; ela só decide com os campos da
/// estrutura aceitos;
/// 3) as recusas de campo e da regra de aplicabilidade, as de coerência, as da regra contra o catálogo, as de
/// citação a modalidade inexistente (422, banco) e, por último, a de nome já usado por outra modalidade viva (409,
/// banco), todas somadas na mesma resposta; cada conferência roda quando o dado dela foi aceito, e o status e o código
/// principais são os da primeira recusa, então só o nome repetido sozinho dá 409;
/// 4) sem recusa, grava, traduzindo a violação do índice único do nome numa corrida em <c>NomeJaExiste</c>.
/// </summary>
public static class AtualizarModalidadeCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarModalidadeCommand command,
        IModalidadeRepository repository,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(fatoRepository);
        ArgumentNullException.ThrowIfNull(precedenciaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Modalidade? modalidade = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        return modalidade is null
            ? NaoEncontrada()
            : await AtualizarAsync(modalidade, command, repository, fatoRepository, precedenciaRepository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarAsync(
        Modalidade modalidade,
        AtualizarModalidadeCommand command,
        IModalidadeRepository repository,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result<PredicadoDnf?> regra = RegraDeAplicabilidadeDaEntrada.Montar(command.RegraDeAplicabilidade);
        DeclaracaoDaModalidade declaracao = command.Declaracao(regra.IsSuccess ? regra.Value : null);
        Result guarda = modalidade.ConferirEdicaoPermitida(declaracao);
        if (guarda.IsFailure)
        {
            return guarda;
        }

        List<FieldError> recusas = await RecusasDaDeclaracaoAsync(
            modalidade, regra, declaracao, fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);

        return await ConcluirAsync(modalidade, declaracao, recusas, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A regra vigente é lida antes de <see cref="Modalidade.Atualizar"/> trocá-la: é ela que diz quais fatos e
    /// valores desativados a regra já citava. A regra montada é conferida contra o catálogo mesmo com outro campo
    /// recusado, pois a conferência só depende dela.
    /// </summary>
    private static async Task<List<FieldError>> RecusasDaDeclaracaoAsync(
        Modalidade modalidade,
        Result<PredicadoDnf?> regra,
        DeclaracaoDaModalidade declaracao,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        PredicadoDnf vigente = modalidade.RegraDeAplicabilidade;
        Result atualizada = modalidade.Atualizar(declaracao);
        List<FieldError> recusas = RegraDeAplicabilidadeDaEntrada.ComAsRecusasDaMontagem(regra, atualizada.IsFailure ? atualizada.Errors : []);
        if (regra.IsSuccess && regra.Value is { } montada)
        {
            recusas.AddRange(await ConferirContraOCatalogoAsync(montada, vigente, fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false));
        }

        return recusas;
    }

    private static async Task<IReadOnlyList<FieldError>> ConferirContraOCatalogoAsync(
        PredicadoDnf regra,
        PredicadoDnf vigente,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        CatalogoDeFatos catalogo = await RegraDeAplicabilidadeDaEntrada
            .CarregarCatalogoAsync(fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        return ConferenciaDaRegraDeAplicabilidade.Conferir(regra, vigente, catalogo);
    }

    private static async Task<List<FieldError>> RecusasDoBancoAsync(
        DeclaracaoDaModalidade declaracao, IReadOnlyList<FieldError> recusasDeCampo, Guid id, IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [.. await ReferenciasDeModalidade.RecusasAsync(declaracao, recusasDeCampo, repository, cancellationToken).ConfigureAwait(false)];
        if (await ConflitosDaModalidade.RecusaDoNomeAsync(declaracao.Nome, recusasDeCampo, id, repository, cancellationToken).ConfigureAwait(false) is { } nome)
        {
            recusas.Add(nome);
        }

        return recusas;
    }

    /// <summary>
    /// <see cref="Modalidade.Atualizar"/> já mutou o agregado rastreado: toda recusa que vem depois dele
    /// descarta a alteração antes de devolver a falha, senão o save automático do Wolverine a persistiria.
    /// </summary>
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
            return await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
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

    private static Result NaoEncontrada() =>
        Result.Failure(new DomainError(ModalidadeErrorCodes.NaoEncontrada, "Modalidade de concorrência não encontrada."));
}

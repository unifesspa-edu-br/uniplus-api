namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Handler do <see cref="CriarModalidadeCommand"/> (convention-based Wolverine).
/// Reúne numa só resposta, nessa ordem: as recusas de campo (construção do agregado e conferência da regra de
/// aplicabilidade contra o catálogo de fatos, 422), a citação a modalidade inexistente (422, no campo citado) e,
/// por último, os conflitos — código reservado ao catálogo legal fixo, código já usado e nome já usado (409, DB).
/// Cada conferência roda quando o dado dela foi aceito, mesmo que outro campo tenha sido recusado (ADR-0125); o
/// status e o código principais são os da primeira recusa: só conflitos dão 409, e conflito junto de campo recusado
/// ou de referência inexistente dá 422. Sem recusa, persiste e protege a corrida check-then-act traduzindo a violação dos índices
/// únicos parciais em <c>CodigoJaExiste</c> ou <c>NomeJaExiste</c>.
/// </summary>
public static class CriarModalidadeCommandHandler
{
    private const string CampoDoCodigo = "codigo";

    public static async Task<Result<Guid>> Handle(
        CriarModalidadeCommand command,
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

        return await CadastrarAsync(command, repository, fatoRepository, precedenciaRepository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> CadastrarAsync(
        CriarModalidadeCommand command,
        IModalidadeRepository repository,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result<PredicadoDnf?> regra = RegraDeAplicabilidadeDaEntrada.Montar(command.RegraDeAplicabilidade);
        DeclaracaoDaModalidade declaracao = command.Declaracao(regra.IsSuccess ? regra.Value : null);
        Result<Modalidade> nova = Modalidade.Criar(command.Codigo, declaracao);
        List<FieldError> recusas = await RecusasDeCampoAsync(regra, nova, fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        recusas.AddRange(await RecusasDoBancoAsync(command.Codigo, declaracao, recusas, repository, cancellationToken).ConfigureAwait(false));

        return recusas.Count > 0
            ? Result<Guid>.ValidationFailure(recusas)
            : await GravarAsync(nova.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<List<FieldError>> RecusasDeCampoAsync(
        Result<PredicadoDnf?> regra,
        Result<Modalidade> modalidade,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        List<FieldError> erros = RegraDeAplicabilidadeDaEntrada.ComAsRecusasDaMontagem(
            regra, modalidade.IsFailure ? modalidade.Errors : []);
        if (regra.IsSuccess && regra.Value is { } regraMontada)
        {
            erros.AddRange(await RecusasDaRegraContraOCatalogoAsync(regraMontada, fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false));
        }

        return erros;
    }

    private static async Task<IReadOnlyList<FieldError>> RecusasDaRegraContraOCatalogoAsync(
        PredicadoDnf regra,
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        CatalogoDeFatos catalogo = await RegraDeAplicabilidadeDaEntrada
            .CarregarCatalogoAsync(fatoRepository, precedenciaRepository, cancellationToken).ConfigureAwait(false);
        return ConferenciaDaRegraDeAplicabilidade.Conferir(regra, vigente: null, catalogo);
    }

    private static async Task<List<FieldError>> RecusasDoBancoAsync(
        string? codigo,
        DeclaracaoDaModalidade declaracao,
        IReadOnlyList<FieldError> recusasDeCampo,
        IModalidadeRepository repository,
        CancellationToken cancellationToken)
    {
        List<FieldError> conflitos = [.. await ReferenciasDeModalidade.RecusasAsync(declaracao, recusasDeCampo, repository, cancellationToken).ConfigureAwait(false)];
        if (await RecusaDoCodigoAsync(codigo, repository, cancellationToken).ConfigureAwait(false) is { } recusaDoCodigo)
        {
            conflitos.Add(recusaDoCodigo);
        }

        if (await ConflitosDaModalidade.RecusaDoNomeAsync(declaracao.Nome, recusasDeCampo, null, repository, cancellationToken).ConfigureAwait(false) is { } recusaDoNome)
        {
            conflitos.Add(recusaDoNome);
        }

        return conflitos;
    }

    /// <summary>
    /// Os 12 códigos legais fixos só nascem do seed. A reserva é do cadastro, não do domínio (a factory os aceita —
    /// reidratação administrativa depende disso). O código recusado pelo formato não é conferido: não há o que
    /// procurar no banco nem o que reservar.
    /// </summary>
    private static async Task<FieldError?> RecusaDoCodigoAsync(
        string? codigo, IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        Result<CodigoModalidade> aceito = CodigoModalidade.Criar(codigo);
        if (aceito.IsFailure)
        {
            return null;
        }

        if (aceito.Value!.EhLegalFixa)
        {
            return new FieldError(CampoDoCodigo, CodigoReservadoErro());
        }

        return await repository.CodigoExisteEntreVivosAsync(aceito.Value.Valor, null, cancellationToken).ConfigureAwait(false)
            ? new FieldError(CampoDoCodigo, UniqueConstraintViolation.CodigoJaExisteErro())
            : null;
    }

    /// <summary>
    /// Protege a corrida entre a consulta de unicidade e o INSERT (check-then-act): o índice único parcial dispara
    /// 23505 e vira o mesmo <c>CodigoJaExiste</c> ou <c>NomeJaExiste</c> do caminho sem corrida — 409 consistente. O filtro do <c>when</c>
    /// garante que outras exceções propagam intactas. A entidade que não foi persistida sai do rastreamento, senão
    /// o save automático do Wolverine repetiria a violação fora deste <c>catch</c>.
    /// </summary>
    private static async Task<Result<Guid>> GravarAsync(
        Modalidade modalidade, IModalidadeRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(modalidade, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (UniqueConstraintViolation.RecusaDoIndiceViolado(ex) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<Guid>.ValidationFailure([recusa]);
        }

        return Result<Guid>.Success(modalidade.Id);
    }

    private static DomainError CodigoReservadoErro() =>
        new(ModalidadeErrorCodes.CriacaoBloqueadaCodigoProtegido,
            "Este código é reservado ao catálogo legal fixo e não pode ser criado por cadastro.");
}

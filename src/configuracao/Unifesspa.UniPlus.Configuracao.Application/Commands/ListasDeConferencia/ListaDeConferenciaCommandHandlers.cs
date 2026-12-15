namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class CriarListaDeConferenciaCommandHandler
{
    public static async Task<Result<Guid>> Handle(CriarListaDeConferenciaCommand command, IListaDeConferenciaRepository repository,
        IDadoCandidatoRepository dados, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        IReadOnlyList<ItemDaListaDeclarado> itens = command.Itens ?? [];
        IReadOnlyList<DadoCandidato> catalogo = await dados.ListarTodosAsync(ct).ConfigureAwait(false);
        bool existe = ListaDeConferencia.CodigoConsultavel(command.Codigo) && await repository.CodigoExisteAsync(command.Codigo!, ct).ConfigureAwait(false);
        List<FieldError> erros = ConferenciaDaLista.Conferir(command.Codigo, command.Nome, command.Descricao, itens, catalogo, (true, existe));
        if (erros.Count > 0) return Result<Guid>.ValidationFailure(erros);
        Result<ListaDeConferencia> lista = ListaDeConferencia.Criar(command.Codigo, command.Nome, command.Descricao, itens);
        return lista.IsFailure ? Result<Guid>.ValidationFailure(lista.Errors) : await GravacaoDaLista.CriarAsync(lista.Value!, repository, unitOfWork, ct).ConfigureAwait(false);
    }
}

public static class AtualizarListaDeConferenciaCommandHandler
{
    public static async Task<Result> Handle(AtualizarListaDeConferenciaCommand command, IListaDeConferenciaRepository repository,
        IDadoCandidatoRepository dados, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ListaDeConferencia? lista = await repository.ObterPorIdAsync(command.Id, ct).ConfigureAwait(false);
        IReadOnlyList<DadoCandidato> catalogo = await dados.ListarTodosAsync(ct).ConfigureAwait(false);
        List<FieldError> erros = ConferenciaDaLista.Conferir(null, command.Nome, command.Descricao, command.Itens ?? [], catalogo, (false, false), lista);
        if (lista is null) erros.Add(new FieldError(null, GravacaoDaLista.NaoEncontrada()));
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        return await AtualizarAsync(command, lista!, unitOfWork, ct).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarAsync(AtualizarListaDeConferenciaCommand command, ListaDeConferencia lista, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        Result resultado = lista.Atualizar(command.Nome, command.Descricao, command.Itens ?? []);
        if (resultado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }
        await unitOfWork.SalvarAlteracoesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }
}

public static class AtivarListaDeConferenciaCommandHandler
{
    public static Task<Result> Handle(AtivarListaDeConferenciaCommand command, IListaDeConferenciaRepository repository, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        return GravacaoDaLista.MutarAsync(command.Id, static lista => Task.FromResult(lista.Ativar()), repository, unitOfWork, ct);
    }
}

public static class DesativarListaDeConferenciaCommandHandler
{
    public static Task<Result> Handle(DesativarListaDeConferenciaCommand command, IListaDeConferenciaRepository repository, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        return GravacaoDaLista.MutarAsync(command.Id, static lista => Task.FromResult(lista.Desativar()), repository, unitOfWork, ct);
    }
}

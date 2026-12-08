namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.RecursosAcessibilidade;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.RecursosAcessibilidade.DadosDeRecursoAcessibilidade;

/// <summary>
/// Exercita os handlers de RecursoAcessibilidade na corrida check-then-act contra
/// Postgres real: a consulta de unicidade não vê o concorrente, o índice único
/// parcial dispara <c>23505</c> no <c>SaveChangesAsync</c> e o handler precisa
/// traduzir a violação no conflito da constraint efetivamente violada — há dois
/// índices na tabela, e trocar um pelo outro mentiria sobre a causa.
/// </summary>
/// <remarks>
/// A corrida é reproduzida de forma determinística por um repositório que declara
/// o valor livre (<see cref="RepositorioComUnicidadeCega"/>), em vez de depender
/// do entrelaçamento real de duas requisições. Cada teste também confere que um
/// <c>SaveChangesAsync</c> posterior — o que o outbox do Wolverine dispara depois
/// que o handler retorna (ADR-0004) — não relança a exceção já traduzida.
/// </remarks>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class RecursoAcessibilidadeCorridaDeUnicidadeTests
{
    private const string Admin = "admin-corrida";
    private const string Descricao = "Descrição de teste";

    private readonly ConfiguracaoDbFixture _fixture;

    public RecursoAcessibilidadeCorridaDeUnicidadeTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Criar em corrida no código devolve CodigoJaExiste e descarta as alterações")]
    public async Task Criar_CorridaNoCodigo_TraduzParaCodigoJaExiste()
    {
        string codigo = CodigoUnico();
        await SemearAsync(codigo, NomeUnico());

        await using UniPlusDbContext ctx = _fixture.CreateDbContext(Admin);
        Result<Guid> resultado = await CriarEmCorridaAsync(ctx, codigo, NomeUnico());

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(("codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste));
        await SaveChangesPosterior(ctx).Should().NotThrowAsync(
            "o handler descartou o rastreamento antes de devolver a falha");
    }

    private static Task<Result<Guid>> CriarEmCorridaAsync(UniPlusDbContext ctx, string codigo, string nome) =>
        CriarRecursoAcessibilidadeCommandHandler.Handle(
            new CriarRecursoAcessibilidadeCommand(codigo, nome, Descricao),
            new RepositorioComUnicidadeCega(ctx), ctx, CancellationToken.None);

    private async Task<Guid> SemearAsync(string codigo, string nome)
    {
        RecursoAcessibilidade recurso = RecursoAcessibilidade.Criar(codigo, nome, Descricao).Value!;

        await using UniPlusDbContext ctx = _fixture.CreateDbContext(Admin);
        ctx.RecursosAcessibilidade.Add(recurso);
        await ctx.SaveChangesAsync();

        return recurso.Id;
    }

    private static Func<Task> SaveChangesPosterior(UniPlusDbContext ctx) =>
        async () => await ctx.SaveChangesAsync();

    /// <summary>
    /// Repositório real, exceto pelas consultas de unicidade: ambas declaram o
    /// valor livre, reproduzindo a janela entre a checagem do handler e o INSERT
    /// concorrente que o índice único parcial rejeita.
    /// </summary>
    private sealed class RepositorioComUnicidadeCega : IRecursoAcessibilidadeRepository
    {
        private readonly RecursoAcessibilidadeRepository _interno;

        public RepositorioComUnicidadeCega(UniPlusDbContext dbContext)
        {
            _interno = new RecursoAcessibilidadeRepository(dbContext);
        }

        public Task<bool> CodigoExisteEntreVivosAsync(string codigo, Guid? excluirId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<bool> NomeExisteEntreVivosAsync(string nome, Guid? excluirId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<RecursoAcessibilidade?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            _interno.ObterPorIdAsync(id, cancellationToken);

        public Task<RecursoAcessibilidade?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken) =>
            _interno.ObterPorIdParaLeituraAsync(id, cancellationToken);

        public Task<IReadOnlyList<RecursoAcessibilidade>> ListarVivosParaLeituraAsync(CancellationToken cancellationToken) =>
            _interno.ListarVivosParaLeituraAsync(cancellationToken);

        public Task<(IReadOnlyList<RecursoAcessibilidade> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
            string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, CancellationToken cancellationToken) =>
            _interno.ListarPaginadoAsync(afterSortKey, afterId, limit, direction, cancellationToken);

        public Task AdicionarAsync(RecursoAcessibilidade recurso, CancellationToken cancellationToken) =>
            _interno.AdicionarAsync(recurso, cancellationToken);

        public void Remover(RecursoAcessibilidade recurso) => _interno.Remover(recurso);
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

/// <summary>O que a consulta pede ao banco, sem banco: a conexão não abre, e toda leitura volta vazia.</summary>
public sealed class CadastrosDaBancaReaderTests
{
    private static readonly CadastrosVisiveis SemVotacao = new(Guid.CreateVersion7());
    private static readonly CadastrosVisiveis ComVotacao = SemVotacao with { VersoesComVotacao = [Guid.CreateVersion7()] };

    [Theory]
    [InlineData(SituacaoDoCadastroNaBanca.Disponivel)]
    [InlineData(SituacaoDoCadastroNaBanca.EmAnalise)]
    [InlineData(SituacaoDoCadastroNaBanca.Concluida)]
    public async Task Listar_ComVotacaoESituacao_SeparaOCalculoPeloModoDaVersao(SituacaoDoCadastroNaBanca situacao)
    {
        string consulta = await ListarAsync(ComVotacao, situacao);

        string porModo = Depois(consulta, "CASE");
        porModo.Should().Contain("versao_configuracao_id = ANY").And.Contain("THEN").And.Contain("ELSE");
        Depois(porModo, "ELSE").Should().Contain("parecer_vigente_id IS N");
    }

    [Theory]
    [InlineData(SituacaoDoCadastroNaBanca.Disponivel)]
    [InlineData(SituacaoDoCadastroNaBanca.Concluida)]
    public async Task Listar_SemVotacaoComSituacao_UsaSoOCalculoDoAtoIndividual(SituacaoDoCadastroNaBanca situacao)
    {
        string consulta = await ListarAsync(SemVotacao, situacao);

        consulta.Should().Contain("designacao_id IS NULL").And.NotContain("versao_configuracao_id = ANY");
    }

    [Fact]
    public async Task ListarVersoesDasChamadas_SoDaBanca_SemRepeticao()
    {
        ConsultasSemBanco consultas = new();
        await using Contexto contexto = CriarContexto(consultas);

        (await new CadastrosDaBancaReader(contexto).ListarVersoesDasChamadasAsync(SemVotacao.BancaId, CancellationToken.None)).Should().BeEmpty();

        consultas.Textos.Should().ContainSingle().Which.Should().Contain("SELECT DISTINCT").And.Contain("banca_id =");
    }

    private static async Task<string> ListarAsync(CadastrosVisiveis visiveis, SituacaoDoCadastroNaBanca? situacao)
    {
        ConsultasSemBanco consultas = new();
        await using Contexto contexto = CriarContexto(consultas);
        await new CadastrosDaBancaReader(contexto).ListarAsync(
            new(visiveis, new(situacao, null, null), new(null, null, 20, PaginationDirection.Next, IncluirTotal: false)), CancellationToken.None);
        return consultas.Textos[0];
    }

    private static string Depois(string texto, string trecho)
    {
        texto.Should().Contain(trecho);
        return texto[texto.IndexOf(trecho, StringComparison.Ordinal)..];
    }

    private static Contexto CriarContexto(ConsultasSemBanco consultas) => new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention()
        .AddInterceptors(consultas, new ConexaoQueNaoAbre()).Options);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }

    private sealed class ConexaoQueNaoAbre : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class ConsultasSemBanco : DbCommandInterceptor
    {
        internal List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            using DataTable vazia = new();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(vazia.CreateDataReader()));
        }
    }
}

namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

/// <summary>Os comandos que cada leitura manda ao banco, sem banco: a primeira conferência responde o valor dado, e as demais, nenhuma linha.</summary>
public sealed class LeitorDasPessoasDoCursoQueryTests
{
    [Fact(DisplayName = "A lista do curso confere o processo e o curso antes de ler, e faz uma consulta para as pessoas e outra para as colocações")]
    public async Task Listar_CursoDoCalculo_TresConsultas()
    {
        RespostasSemBanco comandos = new(existe: true);

        (await LerAsync(comandos, static leitor => leitor.ListarAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()))).Should().BeEmpty();

        comandos.Textos.Should().SatisfyRespectively(
            static conferencia => conferencia.Should().Contain("processo_seletivo_id =").And.Contain("ofertas_do_calculo"),
            static pessoas => pessoas.Should().Contain("participacoes_na_classificacao").And.Contain("inscricoes_no_calculo")
                .And.Contain("LEFT JOIN selecao.classificados_nas_vagas").And.NotContain("cpf"),
            static colocacoes => colocacoes.Should().Contain("colocacoes_na_lista_de_espera"));
    }

    [Fact(DisplayName = "Com uma inscrição informada, as pessoas e as colocações são filtradas por ela no banco")]
    public async Task Listar_UmaInscricao_FiltraNoBanco()
    {
        RespostasSemBanco comandos = new(existe: true);

        (await LerAsync(comandos, static leitor => leitor.ListarAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()))).Should().BeEmpty();

        comandos.Textos.Skip(1).Should().HaveCount(2).And.OnlyContain(static texto => texto.Contains("inscricao_id = @", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O curso que não é do cálculo ou o cálculo de outro processo dá nulo, sem ler ninguém")]
    public async Task Listar_ForaDoCalculo_NuloSemLerPessoas()
    {
        RespostasSemBanco comandos = new(existe: false);

        (await LerAsync(comandos, static leitor => leitor.ListarAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()))).Should().BeNull();

        comandos.Textos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A leitura das inscrições pedidas filtra no banco pelo processo, pelo curso e por elas")]
    public async Task LerNoCurso_FiltraNoBanco()
    {
        RespostasSemBanco comandos = new(existe: null);

        (await LerAsync(comandos, static leitor => leitor.LerNoCursoAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()]))).Should().BeEmpty();

        comandos.Textos.Should().ContainSingle().Which.Should().Contain("processo_seletivo_id =").And.Contain("oferta_curso_origem_id =")
            .And.Contain("inscricao_id = ANY").And.NotContain("classificados_nas_vagas");
    }

    private static async Task<T> LerAsync<T>(RespostasSemBanco comandos, Func<LeitorDasPessoasDoCurso, Task<T>> ler)
    {
        await using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>().UseNpgsql("Host=sem-banco;Database=modelo")
            .UseSnakeCaseNamingConvention().AddInterceptors(new ConexaoSemBanco(), comandos).Options);
        return await ler(new(contexto));
    }

    private sealed class Contexto(DbContextOptions<Contexto> opcoes) : UniPlusDbContext(opcoes)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }

    private sealed class ConexaoSemBanco : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    /// <param name="existe">A resposta do primeiro comando, quando ele só confere a existência; nulo quando não há essa conferência.</param>
    private sealed class RespostasSemBanco(bool? existe) : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            using DataTable linhas = existe is { } resposta && Textos.Count == 1 ? Existencia(resposta) : SemLinhas();
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(linhas.CreateDataReader()));
        }

        private static DataTable Existencia(bool resposta)
        {
            DataTable linhas = new() { Columns = { { "existe", typeof(bool) } } };
            linhas.Rows.Add(resposta);
            return linhas;
        }

        // O EF recusa a resposta com menos colunas do que a consulta pede, mesmo sem linha nenhuma.
        private static DataTable SemLinhas()
        {
            DataTable linhas = new();
            linhas.Columns.AddRange([.. Enumerable.Range(0, 40).Select(static _ => new DataColumn())]);
            return linhas;
        }
    }
}

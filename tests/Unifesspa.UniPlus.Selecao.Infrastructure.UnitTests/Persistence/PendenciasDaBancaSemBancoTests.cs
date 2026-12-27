namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Os comandos das contagens que impedem o encerramento da banca, sem banco.</summary>
public sealed class PendenciasDaBancaSemBancoTests : IAsyncDisposable
{
    private readonly ContagensSemBanco _comandos = new();
    private readonly Contexto _contexto;

    public PendenciasDaBancaSemBancoTests() => _contexto = new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=sem-banco;Database=modelo").UseSnakeCaseNamingConvention()
        .AddInterceptors(new ConexaoSemBanco(), _comandos).Options);

    public ValueTask DisposeAsync() => _contexto.DisposeAsync();

    [Fact(DisplayName = "Os julgamentos sem decisão se contam pelo último encaminhamento, sem ler conteúdo cifrado")]
    public async Task JulgamentosSemDecisao_Traduz()
    {
        using JulgamentoSemBanco cifra = new(TipoMotivoDeDecisao.Classificacao);
        JulgamentosDeRecursoRepository julgamentos = new(_contexto, cifra.Cifra, cifra.Indice);

        await julgamentos.ContarSemDecisaoNaBancaAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        _comandos.Textos.Should().ContainSingle().Which.Should()
            .Contain("encaminhamentos_do_recurso").And.Contain("decisoes_de_recurso").And.Contain("numero").And.NotContain("cifrad");
    }

    [Fact(DisplayName = "Os reexames sem conclusão se contam pela última versão, sem a inscrição cancelada e sem esperar o fim do prazo")]
    public async Task ReexamesSemConclusao_Traduz()
    {
        ReexamesDosRecursosRepository reexames = new(_contexto);

        await reexames.ContarSemConclusaoNaBancaAsync(Guid.CreateVersion7());

        _comandos.Textos.Should().ContainSingle().Which.Should()
            .Contain("documentos_reenviados").And.Contain("reexames_de_documento").And.Contain("inscricoes")
            .And.Contain("numero").And.NotContain("prazos_de_recurso").And.NotContain("conteudo");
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

    // Guarda o texto do comando e responde que a contagem é zero.
    private sealed class ContagensSemBanco : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            DataTable contagem = new();
            contagem.Columns.Add("quantidade", typeof(int));
            contagem.Rows.Add(0);
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(contagem.CreateDataReader()));
        }
    }
}

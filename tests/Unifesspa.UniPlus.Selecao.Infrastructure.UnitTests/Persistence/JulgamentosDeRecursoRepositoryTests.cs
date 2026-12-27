namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Ao gravar um ato, só as linhas novas entram, e as já gravadas ficam como estão.</summary>
public sealed class JulgamentosDeRecursoRepositoryTests
{
    [Fact]
    public async Task ContarSemDecisaoPorBanca_TraduzUmaConsultaSemDadosCifrados()
    {
        ComandosSemBanco comandos = new();
        await using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=sem-banco;Database=modelo").UseSnakeCaseNamingConvention()
            .AddInterceptors(new ConexaoSemBanco(), comandos).Options);
        using JulgamentoSemBanco cifra = new(TipoMotivoDeDecisao.Classificacao);
        JulgamentosDeRecursoRepository repositorio = new(contexto, cifra.Cifra, cifra.Indice);

        IReadOnlyDictionary<Guid, int> resultado = await repositorio.ContarSemDecisaoPorBancaAsync(Guid.CreateVersion7(), [Guid.CreateVersion7()]);

        resultado.Should().BeEmpty();
        comandos.Textos.Should().ContainSingle().Which.Should().Contain("encaminhamentos_do_recurso")
            .And.Contain("decisoes_de_recurso").And.Contain("GROUP BY").And.Contain("numero").And.NotContain("cifrad");
    }

    [Fact(DisplayName = "O que se acrescenta a um julgamento já gravado entra como linha nova, e nada do que estava gravado muda")]
    public async Task AtoNovo_SoIncluiLinhas()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.AnaliseDocumental);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        teste.Contexto.ChangeTracker.AcceptAllChanges();
        byte[] jaGravado = teste.Proposta.ResultadoCifrado!;

        PropostaDoJulgamento nova = teste.Julgamento.Propor(JulgamentoSemBanco.Presidencia).Value!;
        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        teste.Contexto.Entry(nova).State.Should().Be(EntityState.Added);
        nova.ResultadoCifrado.Should().NotBeNull();
        teste.Proposta.ResultadoCifrado.Should().BeSameAs(jaGravado);
        teste.Contexto.ChangeTracker.Entries().Where(static linha => linha.State != EntityState.Unchanged).Should().ContainSingle();
    }

    [Fact(DisplayName = "O julgamento novo entra inteiro, com cada parte como linha nova")]
    public async Task JulgamentoNovo_EntraInteiro()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.Classificacao, SentidoDoMotivo.Favoravel);

        teste.Contexto.ChangeTracker.Entries().Should().HaveCount(6).And.OnlyContain(static linha => linha.State == EntityState.Added);
    }

    [Fact(DisplayName = "Preparar um julgamento que o contexto não rastreia é erro, porque nada dele seria gravado")]
    public async Task JulgamentoNaoRastreado_Lanca()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.Classificacao);

        Func<Task> preparar = () => teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        await preparar.Should().ThrowAsync<InvalidOperationException>();
        teste.Contexto.ChangeTracker.Entries().Should().BeEmpty();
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

    private sealed class ComandosSemBanco : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            using DataTable linhas = new();
            linhas.Columns.Add("banca_id", typeof(Guid));
            linhas.Columns.Add("count", typeof(int));
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(linhas.CreateDataReader()));
        }
    }
}

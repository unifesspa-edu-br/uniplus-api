namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Data;
using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Os comandos das leituras que dizem se a banca pode julgar um recurso, sem banco: a consulta se traduz, e a de quem avaliou
/// não pede conteúdo cifrado.
/// </summary>
public sealed class LeiturasDoImpedimentoSemBancoTests : IAsyncDisposable
{
    private readonly ComandosSemBanco _comandos = new();
    private readonly Contexto _contexto;

    public LeiturasDoImpedimentoSemBancoTests() => _contexto = new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=sem-banco;Database=modelo").UseSnakeCaseNamingConvention()
        .AddInterceptors(new ConexaoSemBanco(), _comandos).Options);

    public ValueTask DisposeAsync() => _contexto.DisposeAsync();

    [Fact(DisplayName = "Quem avaliou vem de quem assinou parecer e de quem integrou votação, só com a conta")]
    public async Task QuemAvaliou_LeSoAsContas()
    {
        AvaliacoesDaConvocacaoRepository avaliacoes = new(_contexto, Options.Create(new TravaDoProcessoOptions()));

        await avaliacoes.ListarQuemAvaliouAsync([Guid.CreateVersion7()], CancellationToken.None);

        _comandos.Textos.Should().SatisfyRespectively(
            static pareceres => pareceres.Should().Contain("registrado_por_conta_id").And.NotContain("conteudo"),
            static votacoes => votacoes.Should().Contain("integrantes_da_votacao").And.Contain("designacoes_na_banca").And.NotContain("conteudo"));
    }

    [Fact(DisplayName = "A falta de envio se confere pela inscrição, pela convocação e pela origem do resultado")]
    public async Task FaltaDeEnvio_Traduz()
    {
        ResultadosDasAvaliacoesRepository resultados = new(_contexto);

        await resultados.NaoConcluiuOEnvioAsync(Guid.CreateVersion7(), Guid.CreateVersion7(), CancellationToken.None);

        _comandos.Textos.Should().ContainSingle().Which.Should().Contain("inscricao_id").And.Contain("convocacao_id").And.Contain("origem");
    }

    [Fact(DisplayName = "A página se limita na própria consulta aos julgamentos já conferidos")]
    public async Task ListaDaBanca_LimitaNaConsulta()
    {
        using JulgamentoSemBanco cifra = new(Regras.Enums.TipoMotivoDeDecisao.Classificacao);
        JulgamentosDeRecursoRepository julgamentos = new(_contexto, cifra.Cifra, cifra.Indice);
        FiltroDaListaDeJulgamentos filtro = new(Situacao: null, DateTimeOffset.UnixEpoch) { SoEstes = [Guid.CreateVersion7()] };

        await julgamentos.ListarDaBancaAsync(Guid.CreateVersion7(), Guid.CreateVersion7(), filtro,
            new PaginaPedida(null, null, 10, PaginationDirection.Next, IncluirTotal: false));
        await julgamentos.ListarEncaminhadosABancaAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        _comandos.Textos.Should().SatisfyRespectively(
            static pagina => pagina.Should().Contain("j.id = ANY (@soEstes)"),
            static todos => todos.Should().Contain("encaminhamentos_do_recurso").And.NotContain("@soEstes"));
    }

    [Fact(DisplayName = "Os julgamentos encaminhados à banca vêm com a decisão, pela qual se sabe quais já estão concluídos")]
    public async Task EncaminhadosABanca_ComADecisao()
    {
        using JulgamentoSemBanco cifra = new(Regras.Enums.TipoMotivoDeDecisao.Classificacao);
        JulgamentosDeRecursoRepository julgamentos = new(_contexto, cifra.Cifra, cifra.Indice);

        await julgamentos.ListarEncaminhadosABancaAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        _comandos.Textos.Should().ContainSingle().Which.Should().Contain("decisoes_de_recurso");
    }

    [Fact(DisplayName = "O que falta reexaminar se conta pela decisão recorrida, com o prazo encerrado e os arquivos de todas as bancas")]
    public async Task PorConcluirDoRecurso_Traduz()
    {
        ReexamesDosRecursosRepository reexames = new(_contexto);

        await reexames.ContarPorConcluirAsync([Guid.CreateVersion7()], DateTimeOffset.UnixEpoch, CancellationToken.None);

        _comandos.Textos.Should().SatisfyRespectively(
            static decisoes => decisoes.Should().Contain("decisoes_recorridas"),
            static recursos => recursos.Should().Contain("fim_exclusivo"),
            static versoes => versoes.Should().Contain("versoes_do_recurso"),
            static arquivos => arquivos.Should().Contain("documentos_reenviados_recurso").And.NotContain("banca_id ="),
            static conclusoes => conclusoes.Should().Contain("reexames_de_documento").And.NotContain("banca_id ="));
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

    // Guarda o texto do comando e responde sem linhas; à pergunta se algo existe, responde que não.
    private sealed class ComandosSemBanco : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(
                Resposta(command.CommandText).CreateDataReader()));
        }

        private static DataTable Resposta(string comando)
        {
            DataTable linhas = new();
            if (comando.Contains("SELECT EXISTS", StringComparison.Ordinal))
            {
                linhas.Columns.Add("existe", typeof(bool));
                linhas.Rows.Add(false);
            }

            return linhas;
        }
    }
}

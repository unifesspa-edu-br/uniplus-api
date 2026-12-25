namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A leitura das votações enquanto o voto que as encerra é confirmado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class OrdemDaLeituraDaVotacaoTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ler_UltimoVotoConfirmadoNoMeioDaLeitura_EncerramentoVemComOsVotosQueContou(bool pelaListagem)
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture, EncerraComOUltimoVoto());
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro);
        AcaoDepoisDosEncerramentos ultimoVoto = new(() => banca.VotarComSucessoAsync(banca.Vice, cadastro));

        VotacoesDaAvaliacao durante = await LerAsync(cadastro.AvaliacaoId, pelaListagem, ultimoVoto);
        VotacoesDaAvaliacao depois = await LerAsync(cadastro.AvaliacaoId, pelaListagem: false);

        int contados = depois.Encerradas.Should().ContainSingle().Which.Integrantes.Count(integrante => integrante.Votou);
        contados.Should().Be(3);
        (durante.Encerradas.Count == 0 || durante.VotosRegistrados == contados).Should().BeTrue(
            "a leitura que traz o encerramento traz os {0} votos contados, e trouxe {1}", contados, durante.VotosRegistrados);
    }

    private static RegraDeDeliberacao EncerraComOUltimoVoto() =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, Suplentes: 0, new(3,
            CriterioDeVotacao.MaioriaSimples.Codigo(),
            DesempateDaVotacao.VotoDaPresidencia.Codigo(),
            EncerramentoDaVotacao.TodosOsTitulares.Codigo(), SemUnanimidade: null))).Value!;

    private async Task<VotacoesDaAvaliacao> LerAsync(Guid avaliacaoId, bool pelaListagem, params IInterceptor[] interceptadores)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention().AddInterceptors(interceptadores).Options);
        VotacoesDaAvaliacaoRepository repositorio = new(contexto, escopo.ServiceProvider.GetRequiredService<ICifradorDoParecer>());
        Guid[] pedidas = [avaliacaoId];
        return pelaListagem
            ? (await repositorio.ListarParaContarAsync(pedidas, CancellationToken.None))[avaliacaoId]
            : await repositorio.ObterAsync(avaliacaoId, CancellationToken.None);
    }

    /// <summary>Executa a ação uma única vez, depois da consulta dos encerramentos e antes da consulta dos votos.</summary>
    private sealed class AcaoDepoisDosEncerramentos(Func<Task> acao) : DbCommandInterceptor
    {
        private int _executada;

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("votacoes_da_avaliacao", StringComparison.Ordinal)
                && Interlocked.Exchange(ref _executada, 1) == 0)
            {
                await acao();
            }

            return result;
        }
    }
}

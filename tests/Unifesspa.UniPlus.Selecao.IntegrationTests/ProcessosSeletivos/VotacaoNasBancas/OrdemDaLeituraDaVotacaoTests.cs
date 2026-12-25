namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Data.Common;
using System.Net;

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
        AcaoAposAConsulta ultimoVoto = new(() => banca.VotarComSucessoAsync(banca.Vice, cadastro), "votacoes_da_avaliacao");

        VotacoesDaAvaliacao durante = await LerAsync(cadastro.AvaliacaoId, pelaListagem, ultimoVoto);
        VotacoesDaAvaliacao depois = await LerAsync(cadastro.AvaliacaoId, pelaListagem: false);

        int contados = depois.Encerradas.Should().ContainSingle().Which.Integrantes.Count(integrante => integrante.Votou);
        contados.Should().Be(3);
        (durante.Encerradas.Count == 0 || durante.VotosRegistrados == contados).Should().BeTrue(
            "a leitura que traz o encerramento traz os {0} votos contados, e trouxe {1}", contados, durante.VotosRegistrados);
    }

    // A devolução lida depois das votações citaria uma que a leitura não traz, e a leitura falharia.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ler_ParecerDevolvidoNoMeioDaLeitura_NaoCitaVotacaoQueALeituraNaoTraz(bool pelaListagem)
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture, EncerraComOUltimoVoto());
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro);
        AcaoAposAConsulta devolucao = new(() => DecidirRegistrarEDevolverAsync(banca, cadastro));

        VotacoesDaAvaliacao durante = await LerAsync(cadastro.AvaliacaoId, pelaListagem, devolucao);
        VotacoesDaAvaliacao depois = await LerAsync(cadastro.AvaliacaoId, pelaListagem: false);

        (durante.NumeroAtual, depois.NumeroAtual).Should().Be((1, 2));
    }

    private static async Task DecidirRegistrarEDevolverAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro)
    {
        await banca.VotarComSucessoAsync(banca.Vice, cadastro);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
        using HttpResponseMessage devolvido = await banca.DevolverAsync(banca.Presidencia, cadastro, parecer.Headers.ETag!.Tag);
        devolvido.StatusCode.Should().Be(HttpStatusCode.Created, await devolvido.Content.ReadAsStringAsync());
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

    /// <summary>Executa a ação uma única vez, depois da primeira consulta que lê a tabela ou, sem tabela, da primeira consulta.</summary>
    private sealed class AcaoAposAConsulta(Func<Task> acao, string? tabela = null) : DbCommandInterceptor
    {
        private int _executada;

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if ((tabela is null || command.CommandText.Contains(tabela, StringComparison.Ordinal))
                && Interlocked.Exchange(ref _executada, 1) == 0)
            {
                await acao();
            }

            return result;
        }
    }
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.EncerramentoDaBancaPelaRota;

/// <summary>A banca encerrada não recebe recurso nem reexamina documento, inclusive quando o pedido chega junto com o encerramento.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class BancaEncerradaNoRecursoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O recurso que chega primeiro à banca é contado pelo encerramento, que espera por ele e é recusado")]
    public async Task RecursoPrimeiro_OEncerramentoERecusado()
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        VinculosDaBanca banca = await processo.BancaDeRecursoAsync();
        RecursoApresentado recurso = await RecorrerAsync(processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using ConsumoDoRecursoApresentado consumo = await IniciarConsumoAsync(escopo.ServiceProvider, banca);
        await consumo.ConsumirAsync(recurso);
        Task<HttpResponseMessage> encerramento = EncerrarAsync(fixture, Rota(processo, banca));
        await consumo.AguardarOutraSessaoEsperandoAsync();

        await consumo.ConfirmarAsync();

        using HttpResponseMessage resposta = await encerramento;
        await ExigirPendenciaAsync(resposta, "A banca ainda tem 1 julgamento de recurso sem decisão.");
        (await JulgamentoAsync(processo, recurso)).Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(banca.BancaId);
    }

    [Fact(DisplayName = "O recurso que chega durante o encerramento é guardado, e o julgamento fica sem encaminhamento")]
    public async Task EncerramentoPrimeiro_ORecursoFicaSemBanca()
    {
        await using CenarioDeDesignacaoParaAutorizacao processo = await CriarProcessoAsync();
        VinculosDaBanca banca = await processo.BancaDeRecursoAsync();
        RecursoApresentado recurso = await RecorrerAsync(processo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        await ConsumirDuranteOEncerramentoAsync(escopo.ServiceProvider, processo, banca, recurso);

        JulgamentoDeRecurso julgamento = await JulgamentoAsync(processo, recurso);
        julgamento.Recursos.Should().ContainSingle();
        julgamento.Encaminhamentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca encerrada não conclui o reexame do documento que chegou depois do encerramento")]
    public async Task Reexame_EmBancaEncerrada_Recusa()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ReexamePelaRotaDeTeste.ComParecerAsync(parecer);
        using HttpResponseMessage encerrada = await EncerrarAsync(fixture, parecer.Leitura.Rota("encerramento"));
        encerrada.StatusCode.Should().Be(HttpStatusCode.NoContent, await encerrada.Content.ReadAsStringAsync());
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);

        using HttpResponseMessage resposta = await ReexamePelaRotaDeTeste.ConcluirAsync(
            fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            resposta, HttpStatusCode.Conflict, "uniplus.selecao.cadastro_de_bancas.banca_encerrada");
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarProcessoAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(
        () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650);

    // O edital lido pelo consumidor é o do PSR, e a decisão contestada é a da classificação dele.
    private Task<RecursoApresentado> RecorrerAsync(CenarioDeDesignacaoParaAutorizacao processo) =>
        JulgamentoComRecursoNoBanco.GravarSemJulgamentoAsync(
            fixture.Factory.Services, processo, PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow.AddHours(-1),
            RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao);

    private static Task<ConsumoDoRecursoApresentado> IniciarConsumoAsync(IServiceProvider servicos, VinculosDaBanca banca) =>
        ConsumoDoRecursoApresentado.IniciarAsync(
            servicos.GetRequiredService<UniPlusDbContext>(), servicos.GetRequiredService<IJulgamentosDeRecurso>(),
            EditalEmVigorDeTeste.PsrComBancas(banca.BancaId));

    private static string Rota(CenarioDeDesignacaoParaAutorizacao processo, VinculosDaBanca banca) =>
        $"/api/selecao/processos-seletivos/{processo.ProcessoId}/fases/{banca.FaseId}/bancas/{banca.BancaId}/encerramento";

    // Encerra a banca sem confirmar, espera o consumidor parar no bloqueio dela e só então confirma as duas transações.
    private async Task ConsumirDuranteOEncerramentoAsync(
        IServiceProvider servicos, CenarioDeDesignacaoParaAutorizacao processo, VinculosDaBanca banca, RecursoApresentado recurso)
    {
        await using UniPlusDbContext quemEncerra = CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString);
        await using IDbContextTransaction transacao = await quemEncerra.Database.BeginTransactionAsync();
        await EncerrarSemConfirmarAsync(quemEncerra, processo.ProcessoId, banca.BancaId);
        await using ConsumoDoRecursoApresentado consumo = await IniciarConsumoAsync(servicos, banca);
        Task consumindo = consumo.ConsumirAsync(recurso);
        await SessaoEsperandoBloqueio.AguardarPorQuemRetemAsync(
            fixture.ConnectionString, ApoioDoBloqueioDaBanca.PidDoBackend(quemEncerra));

        await transacao.CommitAsync();
        await consumindo;
        await consumo.ConfirmarAsync();
    }

    private static async Task EncerrarSemConfirmarAsync(UniPlusDbContext banco, Guid processoId, Guid bancaId)
    {
        await new ComposicaoDaBancaRepository(banco, Options.Create(new TravaDoProcessoOptions()))
            .TravarParaEncaminharAsync(processoId, [bancaId], default);
        CadastroDaBancaRepository cadastros = new(banco);
        CadastroDaBanca? gravado = await cadastros.ObterAsync(processoId, bancaId, default);
        CadastroDaBanca cadastro = gravado
            ?? CadastroDaBanca.AbrirParaDeclarada((await cadastros.ObterBancaAsync(processoId, bancaId, default))!);
        cadastro.Encerrar(new(TestAuthHandler.DefaultIssuer, "gestora.ficticia"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        if (gravado is null)
        {
            cadastros.Adicionar(cadastro);
        }

        await banco.SaveChangesAsync();
    }

    private async Task<JulgamentoDeRecurso> JulgamentoAsync(CenarioDeDesignacaoParaAutorizacao processo, RecursoApresentado recurso)
    {
        await using UniPlusDbContext banco = CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString);
        return await banco.JulgamentosDeRecurso.AsNoTracking()
            .Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .SingleAsync(julgamento => julgamento.ProcessoSeletivoId == processo.ProcessoId && julgamento.InscricaoId == recurso.InscricaoId);
    }
}

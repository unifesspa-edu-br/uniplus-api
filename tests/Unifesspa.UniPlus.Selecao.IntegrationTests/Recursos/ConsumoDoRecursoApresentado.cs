namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// O consumidor do recurso recebido em uma transação própria, que o teste confirma ou desfaz quando quer. A transação que não foi
/// confirmada se desfaz no descarte.
/// </summary>
internal sealed class ConsumoDoRecursoApresentado : IAsyncDisposable
{
    private readonly UniPlusDbContext _contexto;
    private readonly IJulgamentosDeRecurso _julgamentos;
    private readonly IRegistroCodecsEnvelope _editais;
    private readonly IDbContextTransaction _transacao;

    private ConsumoDoRecursoApresentado(
        UniPlusDbContext contexto, IJulgamentosDeRecurso julgamentos, IRegistroCodecsEnvelope editais, IDbContextTransaction transacao)
    {
        (_contexto, _julgamentos, _editais, _transacao) = (contexto, julgamentos, editais, transacao);
    }

    /// <summary>Abre a transação no contexto, que passa a ser descartado por este consumo.</summary>
    /// <param name="editais">Quem lê o edital da versão em vigor.</param>
    internal static async Task<ConsumoDoRecursoApresentado> IniciarAsync(
        UniPlusDbContext contexto, IJulgamentosDeRecurso julgamentos, IRegistroCodecsEnvelope editais) =>
        new(contexto, julgamentos, editais, await contexto.Database.BeginTransactionAsync());

    /// <summary>Consome o recurso em uma transação própria e a confirma, com o edital informado em vigor.</summary>
    internal static async Task ConsumirEConfirmarAsync(InscricaoDbFixture fixture, RecursoApresentado recurso, IRegistroCodecsEnvelope editais)
    {
        await using ConsumoDoRecursoApresentado consumo = await IniciarAsync(fixture, editais);
        await consumo.ConsumirAsync(recurso);
        await consumo.ConfirmarAsync();
    }

    /// <summary>
    /// Consome os dois recursos ao mesmo tempo e exige que o segundo falhe pela chave única informada. Ele só chega à gravação com o
    /// primeiro gravado e não confirmado, e por isso não viu, na leitura, o que o primeiro gravou.
    /// </summary>
    internal static async Task ExigirQueOSegundoFalheAsync(
        InscricaoDbFixture fixture, RecursoApresentado primeiro, RecursoApresentado segundo, IRegistroCodecsEnvelope editais, string chave)
    {
        await using ConsumoDoRecursoApresentado queGrava = await IniciarAsync(fixture, editais);
        await queGrava.ConsumirAsync(primeiro);
        await using ConsumoDoRecursoApresentado queFalha = await IniciarAsync(fixture, editais);
        Task espera = queFalha.ConsumirAsync(segundo);
        await queGrava.AguardarOutraSessaoEsperandoAsync();
        await queGrava.ConfirmarAsync();

        await CenarioDoJulgamentoEmCurso.ExigirChaveRepetidaAsync(() => espera, chave);
    }

    private static Task<ConsumoDoRecursoApresentado> IniciarAsync(InscricaoDbFixture fixture, IRegistroCodecsEnvelope editais)
    {
        UniPlusDbContext contexto = fixture.CreateDbContext();
        return IniciarAsync(contexto, new JulgamentosDeRecursoRepository(contexto, fixture.Encryption, fixture.BlindIndex), editais);
    }

    internal Task ConsumirAsync(RecursoApresentado recurso)
    {
        ProcessoSeletivoRepository processos = new(_contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions()));
        return RecursoApresentadoHandler.Handle(
            new RecursoApresentadoEvent(recurso.ProcessoSeletivoId, recurso.Id, recurso.ApresentadoEm), processos,
            new AberturaDoJulgamento(_julgamentos, TimeProvider.System), Encaminhamento(processos), _contexto, CancellationToken.None);
    }

    private EncaminhamentoDosRecursos Encaminhamento(ProcessoSeletivoRepository processos) => new(
        _julgamentos, new DestinoForaDeChamada(new PrazoDeRecursoRepository(_contexto), new ConfiguracaoVigenteDoProcesso(processos, _editais)),
        new DistribuicaoDoRecursoDeChamada(
            new BancasDoRecursoDaChamada(new ConvocacaoReader(_contexto, TimeProvider.System), new ConfiguracaoVigenteDoProcesso(processos, _editais)),
            new FormaDeEncaminhamentoRepository(_contexto, Options.Create(new TravaDoProcessoOptions())),
            new AptidaoDasBancasDoRecurso(new ComposicaoDaBancaRepository(_contexto, Options.Create(new TravaDoProcessoOptions())),
                new CadastroDaBancaRepository(_contexto), new QuemAvaliouAPessoa(
                    new AvaliacoesDaConvocacaoRepository(_contexto, Options.Create(new TravaDoProcessoOptions())),
                    new ResultadosDasAvaliacoesRepository(_contexto), new ConvocacaoReader(_contexto, TimeProvider.System),
                    ComandosDaAgendaNaTransacao.Repositorio(_contexto)), _julgamentos, TimeProvider.System)),
        new CadastroDaBancaSobTrava(
            null!, new ComposicaoDaBancaRepository(_contexto, Options.Create(new TravaDoProcessoOptions())),
            new CadastroDaBancaRepository(_contexto)),
        TimeProvider.System, NullLogger<EncaminhamentoDosRecursos>.Instance);

    internal Task ConfirmarAsync() => _transacao.CommitAsync();

    /// <summary>Espera o banco registrar outra sessão parada por uma linha que esta transação gravou.</summary>
    internal Task AguardarOutraSessaoEsperandoAsync() => SessaoEsperandoBloqueio.AguardarPorQuemRetemAsync(
        _contexto.Database.GetConnectionString() ?? throw new InvalidOperationException("O contexto do teste não tem conexão com o banco."),
        ((NpgsqlConnection)_contexto.Database.GetDbConnection()).ProcessID);

    public async ValueTask DisposeAsync()
    {
        await _transacao.DisposeAsync();
        await _contexto.DisposeAsync();
    }
}

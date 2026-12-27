namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EventoDaDecisaoSobreNotaTests
{
    [Theory]
    [InlineData(SentidoDoMotivo.Favoravel, false)]
    [InlineData(SentidoDoMotivo.Desfavoravel, false)]
    [InlineData(SentidoDoMotivo.Favoravel, true)]
    [InlineData(SentidoDoMotivo.Desfavoravel, true)]
    public async Task Decidir_ComNotasGravadas_Publica(SentidoDoMotivo sentido, bool individual)
    {
        CenarioDaBancaQueJulga cenario = Criar(individual);
        ProporComNotas(cenario);
        if (!individual) { await VotarAsync(cenario, sentido); }
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(sentido);
        cenario.Escolher(motivo);
        (Result<ReciboDaDecisaoDoRecursoDto> resposta, IEnumerable<object> eventos) = await cenario.DecidirComEventosAsync(motivo.MotivoDeDecisaoOrigemId);
        resposta.IsSuccess.Should().BeTrue();
        DecisaoDeRecurso decisao = cenario.Julgamento.Decisao!;
        DecisaoDeRecursoSobreNotaEvent evento = eventos.Should().ContainSingle().Which.Should().BeOfType<DecisaoDeRecursoSobreNotaEvent>().Subject;
        (evento.ProcessoSeletivoId, evento.JulgamentoId, evento.DecisaoId, evento.DecididaEm)
            .Should().Be((cenario.Julgamento.ProcessoSeletivoId, cenario.Julgamento.Id, decisao.Id, decisao.DecididaEm));
    }

    [Fact]
    public async Task Decidir_SemNotas_NaoPublica()
    {
        CenarioDaBancaQueJulga cenario = new(tipo: TipoMotivoDeDecisao.AnaliseDocumental);
        await cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        (Result<ReciboDaDecisaoDoRecursoDto> resposta, IEnumerable<object> eventos) = await cenario.DecidirComEventosAsync(motivo.MotivoDeDecisaoOrigemId);
        resposta.IsSuccess.Should().BeTrue();
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_Recusada_NaoPublica()
    {
        CenarioDaBancaQueJulga cenario = Criar(false);
        ProporComNotas(cenario);
        (Result<ReciboDaDecisaoDoRecursoDto> resposta, IEnumerable<object> eventos) = await cenario.DecidirComEventosAsync(null);
        resposta.IsFailure.Should().BeTrue();
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_FalhaAoGravar_NaoPublica()
    {
        CenarioDaBancaQueJulga cenario = Criar(false);
        ProporComNotas(cenario);
        await VotarAsync(cenario, SentidoDoMotivo.Desfavoravel);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        DbUpdateException erro = new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento));
        cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw erro);
        (Result<ReciboDaDecisaoDoRecursoDto> resposta, IEnumerable<object> eventos) = await cenario.DecidirComEventosAsync(motivo.MotivoDeDecisaoOrigemId);
        resposta.IsFailure.Should().BeTrue();
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Apurar_CursoValidoECursoEliminado_GravaSomenteAvaliacaoDoValido()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAsync(SentidoDoMotivo.Favoravel);
        Guid curso = Guid.NewGuid();
        ContextoDasNotasDaProposta contexto = Contexto(curso, false);
        AvaliacaoParaProposta eliminado = contexto.Avaliacoes[0] with { OfertaCursoId = Guid.NewGuid(), TodasAsLinhasEliminadasNoCurso = true };
        contexto = contexto with { Avaliacoes = [contexto.Avaliacoes[0], eliminado] };
        NotasDaDecisaoDeRecurso resultado = NotasDaDecisaoDeRecurso.Apurar(cenario.Julgamento, cenario.Julgamento.Propostas[0], contexto);
        resultado.Avaliacoes.Should().ContainSingle().Which.OfertaCursoId.Should().Be(curso);
        resultado.Lancamentos.Should().HaveCount(5);
    }

    [Fact]
    public async Task Apurar_NotasIguais_NaoCriaRegistros()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAsync(SentidoDoMotivo.Favoravel);
        ContextoDasNotasDaProposta contexto = Contexto(Guid.NewGuid(), true);
        NotasDaDecisaoDeRecurso resultado = NotasDaDecisaoDeRecurso.Apurar(cenario.Julgamento, cenario.Julgamento.Propostas[0], contexto);
        resultado.Avaliacoes.Should().BeEmpty();
        resultado.Lancamentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Desfavoravel_GravaSomenteProcessamento()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAsync(SentidoDoMotivo.Desfavoravel);
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        DecisaoDeRecursoSobreNotaEvent evento = Evento(cenario);
        repositorio.ObterJulgamentoAsync(evento.ProcessoSeletivoId, evento.JulgamentoId, default).Returns(cenario.Julgamento);
        cenario.UnidadeDeTrabalho.ClearReceivedCalls();
        await DecisaoDeRecursoSobreNotaHandler.Handle(evento, new(cenario.Processos, repositorio, Leitura(cenario)), cenario.UnidadeDeTrabalho, default);
        repositorio.Received(1).Adicionar(Arg.Is<NotasDaDecisaoDeRecurso>(n => n.Avaliacoes.Count == 0 && n.Lancamentos.Count == 0),
            Arg.Is<DecisaoComNotaProcessada>(p => p.DecisaoId == evento.DecisaoId));
        await cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_DecisaoProcessada_NaoGravaNovamente()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAsync(SentidoDoMotivo.Favoravel);
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        DecisaoDeRecursoSobreNotaEvent evento = Evento(cenario);
        repositorio.JaProcessadaAsync(evento.DecisaoId, default).Returns(true);
        cenario.UnidadeDeTrabalho.ClearReceivedCalls();
        await DecisaoDeRecursoSobreNotaHandler.Handle(evento, new(cenario.Processos, repositorio, Leitura(cenario)), cenario.UnidadeDeTrabalho, default);
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        await cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(default);
    }

    private static DecisaoDeRecursoSobreNotaEvent Evento(CenarioDaBancaQueJulga cenario) =>
        new(cenario.Julgamento.ProcessoSeletivoId, cenario.Julgamento.Id, cenario.Julgamento.Decisao!.Id, cenario.Julgamento.Decisao.DecididaEm);

    private static LeituraDoContextoDasNotas Leitura(CenarioDaBancaQueJulga cenario) =>
        new(new(cenario.Processos, Substitute.For<IRegistroCodecsEnvelope>()), Substitute.For<IInscritosDaEdicaoDoEnem>(),
            Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(), new(Substitute.For<IAvaliacoesDaEtapaReader>(),
                Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));

    private static ContextoDasNotasDaProposta Contexto(Guid curso, bool existente)
    {
        EdicaoDoEnemDaNota edicao = EdicaoDoEnemDaNota.De("2025");
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 500m, SituacaoDaProvaNoEnem.Presente))];
        AvaliacaoVigente? avaliacao = existente ? new(Guid.NewGuid(), curso, "GRUPO", edicao, SituacaoDaAvaliacao.Apurada, null, areas) : null;
        return new([edicao], [new(edicao, curso, "GRUPO", avaliacao, avaliacao, pesos, false)]) { EtapaProcessoId = Guid.NewGuid() };
    }

    private static async Task<CenarioDaBancaQueJulga> DecididoAsync(SentidoDoMotivo sentido)
    {
        CenarioDaBancaQueJulga cenario = Criar(false);
        await PrepararDecisaoAsync(cenario, sentido);
        return cenario;
    }

    internal static async Task PrepararDecisaoAsync(CenarioDaBancaQueJulga cenario, SentidoDoMotivo sentido)
    {
        ProporComNotas(cenario);
        await VotarAsync(cenario, sentido);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(sentido);
        cenario.Escolher(motivo);
        (await cenario.DecidirComEventosAsync(motivo.MotivoDeDecisaoOrigemId)).Item1.ValorEsperado();
    }

    private static CenarioDaBancaQueJulga Criar(bool individual)
    {
        CenarioDaBancaQueJulga cenario = individual ? CenarioDaBancaQueJulga.DeUmaSoPessoa(TipoMotivoDeDecisao.Classificacao) : new();
        if (individual) { cenario.Entregar(cenario.Presidencia); }
        return cenario;
    }

    private static void ProporComNotas(CenarioDaBancaQueJulga cenario)
    {
        EdicaoDoEnemDaNota edicao = EdicaoDoEnemDaNota.De("2025");
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta("2025", a, 500m, SituacaoDaProvaNoEnem.Presente))];
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ContextoDasNotasDaProposta contexto = new([edicao], [new(edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, false)]);
        cenario.Julgamento.Propor(new(new(cenario.Presidencia.Pessoa, cenario.Banca.LugaresNoDia(2),
            JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)), new(CenarioDaBancaQueJulga.FimDoPrazo, 0)), new(notas), contexto).ValorEsperado();
    }

    private static async Task VotarAsync(CenarioDaBancaQueJulga cenario, SentidoDoMotivo sentido)
    {
        await cenario.VotarAsync(cenario.Integrante, sentido.Codigo());
        await cenario.VotarAsync(cenario.Presidencia, sentido.Codigo());
        (await cenario.EncerrarAsync()).ValorEsperado();
    }
}

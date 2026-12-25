namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os grupos, o tempo da espera e a falta de resposta da consulta ao sistema acadêmico.</summary>
public sealed class ConsultaAoSistemaAcademicoTests
{
    private readonly IConsultaDoVinculoAtivo _academico = Substitute.For<IConsultaDoVinculoAtivo>();
    private readonly FakeTimeProvider _relogio = new();
    private readonly List<int> _grupos = [];

    [Fact(DisplayName = "Quem passa do tamanho de um grupo é consultado no seguinte, e todos têm resposta")]
    public async Task Consultar_MaisDeUmGrupo_TodosRespondidos()
    {
        Cpf[] cpfs = CpfsFicticios.Sequencia(IConsultaDoVinculoAtivo.MaximoDeCpfs + 1);
        Respondendo(static (grupo, _) => Task.FromResult<ResultadoDaConsultaDoVinculo>(Obtidos(grupo)));

        IReadOnlyDictionary<Cpf, bool> respostas = await ConsultarAsync(cpfs);

        _grupos.Should().Equal(IConsultaDoVinculoAtivo.MaximoDeCpfs, 1);
        respostas.Keys.Should().BeEquivalentTo(cpfs);
    }

    [Fact(DisplayName = "O grupo sem resposta encerra a consulta, e o que já foi respondido continua valendo")]
    public async Task Consultar_GrupoSemResposta_ParaNele()
    {
        Cpf[] cpfs = CpfsFicticios.Sequencia((2 * IConsultaDoVinculoAtivo.MaximoDeCpfs) + 1);
        Respondendo((grupo, _) => Task.FromResult<ResultadoDaConsultaDoVinculo>(_grupos.Count == 1
            ? Obtidos(grupo)
            : new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada)));

        IReadOnlyDictionary<Cpf, bool> respostas = await ConsultarAsync(cpfs);

        _grupos.Should().HaveCount(2);
        respostas.Keys.Should().BeEquivalentTo(cpfs.Take(IConsultaDoVinculoAtivo.MaximoDeCpfs));
    }

    [Fact(DisplayName = "No fim do tempo, a espera termina como falta de resposta")]
    public async Task Consultar_FimDoTempo_SemResposta()
    {
        Respondendo(static async (grupo, cancelamento) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancelamento);
            return Obtidos(grupo);
        });

        Task<IReadOnlyDictionary<Cpf, bool>> consulta = ConsultarAsync([PersonasDeTeste.FernandaDrumond]);
        consulta.IsCompleted.Should().BeFalse();
        _relogio.Advance(ConsultaAoSistemaAcademico.TempoLimite);

        (await consulta).Should().BeEmpty();
    }

    [Fact(DisplayName = "O tempo que acaba no segundo grupo não desfaz o que o primeiro respondeu")]
    public async Task Consultar_FimDoTempoNoSegundoGrupo_MantemOPrimeiro()
    {
        Cpf[] cpfs = CpfsFicticios.Sequencia(IConsultaDoVinculoAtivo.MaximoDeCpfs + 1);
        Respondendo(async (grupo, cancelamento) =>
        {
            await Task.Delay(_grupos.Count == 1 ? TimeSpan.Zero : Timeout.InfiniteTimeSpan, cancelamento);
            return Obtidos(grupo);
        });

        Task<IReadOnlyDictionary<Cpf, bool>> consulta = ConsultarAsync(cpfs);
        _relogio.Advance(ConsultaAoSistemaAcademico.TempoLimite);

        (await consulta).Keys.Should().BeEquivalentTo(cpfs.Take(IConsultaDoVinculoAtivo.MaximoDeCpfs));
        _grupos.Should().HaveCount(2);
    }

    [Fact(DisplayName = "O cancelamento de quem pediu não vira falta de resposta")]
    public async Task Consultar_Cancelada_PropagaOCancelamento()
    {
        using CancellationTokenSource pedido = new();
        Respondendo(static async (grupo, cancelamento) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancelamento);
            return Obtidos(grupo);
        });

        Task consulta = ConsultarAsync([PersonasDeTeste.FernandaDrumond], pedido.Token);
        await pedido.CancelAsync();

        await FluentActions.Awaiting(() => consulta).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact(DisplayName = "O CPF repetido é consultado uma vez, e sem CPF algum não há consulta")]
    public async Task Consultar_RepetidoOuNenhum_SemConsultaAMais()
    {
        Respondendo(static (grupo, _) => Task.FromResult<ResultadoDaConsultaDoVinculo>(Obtidos(grupo)));

        (await ConsultarAsync([])).Should().BeEmpty();
        await ConsultarAsync([PersonasDeTeste.FernandaDrumond, PersonasDeTeste.FernandaDrumond]);

        _grupos.Should().Equal(1);
    }

    private Task<IReadOnlyDictionary<Cpf, bool>> ConsultarAsync(Cpf[] cpfs, CancellationToken cancelamento = default) =>
        new ConsultaAoSistemaAcademico(_academico, _relogio).ConsultarAsync(cpfs, cancelamento);

    private void Respondendo(Func<IReadOnlyCollection<Cpf>, CancellationToken, Task<ResultadoDaConsultaDoVinculo>> resposta) =>
        _academico.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
        {
            IReadOnlyCollection<Cpf> grupo = chamada.Arg<IReadOnlyCollection<Cpf>>();
            _grupos.Add(grupo.Count);
            return resposta(grupo, chamada.Arg<CancellationToken>());
        });

    private static VinculosObtidos Obtidos(IReadOnlyCollection<Cpf> grupo) =>
        new VinculosObtidos(grupo.ToDictionary(static cpf => cpf, static _ => true));
}

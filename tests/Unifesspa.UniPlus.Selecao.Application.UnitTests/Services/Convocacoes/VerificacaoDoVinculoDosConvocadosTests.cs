namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VerificacaoDoVinculoDosConvocadosTests
{
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IConsultasDeVinculoRepository _guardadas = Substitute.For<IConsultasDeVinculoRepository>();
    private readonly IAcessoNaFaseDoProcesso _acesso = Substitute.For<IAcessoNaFaseDoProcesso>();
    private readonly ICpfsDasInscricoes _cpfs = Substitute.For<ICpfsDasInscricoes>();
    private readonly IConsultaDoVinculoAtivo _academico = Substitute.For<IConsultaDoVinculoAtivo>();
    private readonly Dictionary<Guid, VinculoVerificado> _respostas = [];
    private readonly DateTimeOffset _agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _fase = Guid.NewGuid();
    private readonly Guid _chamada = Guid.NewGuid();

    [Fact(DisplayName = "Com 700 pendentes, cada pedido verifica até 500 e informa quantos faltam")]
    public async Task Verificar_SetecentasPendentes_ConsultaEmDoisPedidos()
    {
        Preparar(700);
        Result<VerificacaoDosConvocadosDto> primeira = await VerificarAsync();
        Result<VerificacaoDosConvocadosDto> segunda = await VerificarAsync();
        primeira.Value.Should().Be(new VerificacaoDosConvocadosDto(500, 200));
        segunda.Value.Should().Be(new VerificacaoDosConvocadosDto(200, 0));
        await _guardadas.Received(2).GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyDictionary<Guid, bool>>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem o registro do acesso, nenhum CPF é lido e nada é consultado")]
    public async Task Verificar_RegistroRecusado_NaoConsulta()
    {
        Preparar(1);
        _acesso.Configure().RegistrarInscricoesExibidasAsync(default!, _processo, _fase, default!, default)
            .ReturnsForAnyArgs(new AcessoNaFase(ResultadoDoAcesso.Negado, new DomainError("Acesso.Negado", "Acesso negado.")));
        (await VerificarAsync()).IsFailure.Should().BeTrue();
        _cpfs.ReceivedCalls().Should().BeEmpty();
        _academico.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico, todos continuam pendentes")]
    public async Task Verificar_SistemaSemResposta_MantemPendentes()
    {
        Preparar(2);
        _academico.Configure().ConsultarAsync(default!, default).ReturnsForAnyArgs(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada));
        (await VerificarAsync()).Value.Should().Be(new VerificacaoDosConvocadosDto(0, 2));
        await _guardadas.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O acesso é registrado antes de ler o CPF, e a gravação vem depois da consulta")]
    public async Task Verificar_AcessoPermitido_RegistraAntesDeLerEConsultar()
    {
        Preparar(1);
        await VerificarAsync();
        Received.InOrder(() =>
        {
            _ = _acesso.RegistrarInscricoesExibidasAsync(Arg.Any<PermissionRequirement>(),
                _processo, _fase, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cpfs.LerAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _academico.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>());
            _ = _guardadas.GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyDictionary<Guid, bool>>(),
                Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A resposta guardada não é consultada de novo")]
    public async Task Verificar_TodasJaGuardadas_NaoConsultaNovamente()
    {
        Preparar(1);
        await VerificarAsync();
        _academico.ClearReceivedCalls();
        (await VerificarAsync()).Value.Should().Be(new VerificacaoDosConvocadosDto(0, 0));
        _academico.ReceivedCalls().Should().BeEmpty();
        await _guardadas.Received(1).GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyDictionary<Guid, bool>>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A falta de um CPF interrompe o pedido sem citar dado da pessoa")]
    public async Task Verificar_CpfAusente_InterrompeSemDadoDaPessoa()
    {
        Preparar(1);
        _cpfs.Configure().LerAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, Cpf>());
        Func<Task> acao = async () => await VerificarAsync();
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Be("Não foi possível obter o CPF de uma inscrição.");
        _academico.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Com resposta inesperada, um grupo menor é verificado e os demais ficam pendentes")]
    public async Task Verificar_RespostaInesperada_ConsultaGrupoMenor()
    {
        Preparar(2);
        _academico.Configure().ConsultarAsync(default!, default).ReturnsForAnyArgs(chamada =>
            chamada.Arg<IReadOnlyCollection<Cpf>>().Count > 1
                ? new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.RespostaInesperada)
                : new VinculosObtidos(chamada.Arg<IReadOnlyCollection<Cpf>>().ToDictionary(static cpf => cpf, static _ => true)));
        (await VerificarAsync()).Value.Should().Be(new VerificacaoDosConvocadosDto(1, 1));
        (await VerificarAsync()).Value.Should().Be(new VerificacaoDosConvocadosDto(1, 0));
    }

    private Task<Result<VerificacaoDosConvocadosDto>> VerificarAsync() => new VerificacaoDoVinculoDosConvocados(
        _convocacoes, _guardadas, _acesso, _cpfs, new ConsultaDoVinculoPorChamada(new(_academico, TimeProvider.System), _guardadas, TimeProvider.System))
        .VerificarAsync(new(_processo, _fase, _chamada), new(_chamada, 1, "habilitacao", Guid.NewGuid(), _agora, _agora, _agora.AddDays(1), false), default);

    private void Preparar(int quantidade)
    {
        Dictionary<Guid, Cpf> pessoas = CpfsFicticios.Sequencia(quantidade).ToDictionary(static _ => Guid.NewGuid());
        _convocacoes.DaChamadaAsync(_chamada, default).Returns(pessoas.Keys.Select(Convocacao).ToArray());
        _guardadas.ObterAsync(default!, default!, default).ReturnsForAnyArgs(_ => new Dictionary<Guid, VinculoVerificado>(_respostas));
        _guardadas.GuardarAsync(default!, default!, default, default).ReturnsForAnyArgs(chamada => Guardar(chamada.Arg<IReadOnlyDictionary<Guid, bool>>()));
        _acesso.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new AcessoNaFase(ResultadoDoAcesso.Permitido, null));
        _cpfs.LerAsync(default, default!, default).ReturnsForAnyArgs(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(id => id, id => pessoas[id]));
        _academico.ConsultarAsync(default!, default).ReturnsForAnyArgs(chamada => new VinculosObtidos(
            chamada.Arg<IReadOnlyCollection<Cpf>>().ToDictionary(static cpf => cpf, static _ => true)));
    }

    private ConvocacaoView Convocacao(Guid inscricao) => new(Guid.NewGuid(), _chamada, inscricao, 1, _processo, "habilitacao",
        Guid.NewGuid(), new(_agora, _agora.AddDays(1)), new(Guid.NewGuid(), "ampla", "Ampla"));

    private Dictionary<Guid, VinculoVerificado> Guardar(IReadOnlyDictionary<Guid, bool> respostas)
    {
        foreach (KeyValuePair<Guid, bool> resposta in respostas) _respostas.TryAdd(resposta.Key, new(resposta.Value, _agora));
        return new Dictionary<Guid, VinculoVerificado>(_respostas);
    }
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IniciarInscricaoRecusaDoDonoTests
{
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Cpf _cpf = PersonasDeTeste.FernandaDrumond;
    private readonly FluxoDaInscricaoDeTeste _cenario = new();

    [Theory]
    [InlineData("conta-outra", "Inscricao.DonoDivergente")]
    [InlineData(null, "Inscricao.ContaIdObrigatorio")]
    public async Task Handle_AtivaDeContaInvalida_RecusaAntesDaLeitura(string? conta, string codigo)
    {
        PrepararUsuario(conta);
        _cenario.Consultas.ObterDonoDaAtivaPorProcessoECpfAsync(_processo, _cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(Guid.CreateVersion7(), "conta-1"));
        Result<InscricaoDto> resultado = await _cenario.IniciarAsync(new IniciarInscricaoCommand(_processo), CancellationToken.None);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        await NaoLeuNemGravouAsync();
        await _cenario.Consultas.DidNotReceiveWithAnyArgs().ObterContasPorProcessoECpfAsync(default, default!, default);
    }

    [Theory]
    [InlineData("conta-1", "conta-outra", "Inscricao.DonoDivergente")]
    [InlineData(null, "conta-1", "Inscricao.ContaIdObrigatorio")]
    public async Task Handle_ContaDeInscricaoAnteriorInvalida_RecusaSemGravar(string? conta, string contaAnterior, string codigo)
    {
        PrepararUsuario(conta);
        _cenario.Consultas.ObterContasPorProcessoECpfAsync(_processo, _cpf, Arg.Any<CancellationToken>())
            .Returns(conta is null ? (IReadOnlyList<string>)[contaAnterior] : [conta, contaAnterior]);
        Result<InscricaoDto> resultado = await _cenario.IniciarAsync(new IniciarInscricaoCommand(_processo), CancellationToken.None);
        resultado.Error!.Code.Should().Be(codigo);
        await NaoLeuNemGravouAsync();
    }

    [Fact]
    public async Task Handle_PrecondicoesInvalidas_RecusaPrimeiroDonoDaAtiva()
    {
        PrepararUsuario("conta-outra");
        _cenario.Consultas.ObterDonoDaAtivaPorProcessoECpfAsync(_processo, _cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(Guid.CreateVersion7(), "conta-1"));
        Result<InscricaoDto> resultado = await _cenario.IniciarAsync(new IniciarInscricaoCommand(_processo), CancellationToken.None);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("Inscricao.DonoDivergente");
        Received.InOrder(() => _ = _cenario.Consultas.ObterDonoDaAtivaPorProcessoECpfAsync(_processo, _cpf, Arg.Any<CancellationToken>()).GetAwaiter().GetResult());
        _cenario.Consultas.ReceivedCalls().Should().ContainSingle();
        await NaoLeuNemGravouAsync();
    }

    [Fact]
    public async Task Handle_AtivaDesapareceEntreConsultas_CriaInscricao()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        (IniciarInscricaoCommandHandlerTests.Cenario cenario, Inscricao ativa) = IniciarInscricaoCommandHandlerTests.ComInscricaoAtiva(cpf);
        cenario.Consultas.ObterPorIdECpfEContaAsync(ativa.Id, cpf, "conta-1", Arg.Any<CancellationToken>()).Returns((Inscricao?)null);
        Result<InscricaoDto> resultado = await IniciarInscricaoCommandHandlerTests.Iniciar(cenario, cpf,
            new RelogioFixo(IniciarInscricaoCommandHandlerTests.DentroDoPeriodo));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await cenario.Inscricoes.Received(1).AdicionarAsync(Arg.Any<Inscricao>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ContaAnteriorDoToken_CriaInscricao()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        IniciarInscricaoCommandHandlerTests.Cenario cenario = IniciarInscricaoCommandHandlerTests.MontarCriacao(cpf);
        cenario.Consultas.ObterContasPorProcessoECpfAsync(IniciarInscricaoCommandHandlerTests.ProcessoId, cpf, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<string>)["conta-1"]);
        Result<InscricaoDto> resultado = await IniciarInscricaoCommandHandlerTests.Iniciar(cenario, cpf,
            new RelogioFixo(IniciarInscricaoCommandHandlerTests.DentroDoPeriodo));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await cenario.Inscricoes.Received(1).AdicionarAsync(Arg.Any<Inscricao>(), Arg.Any<CancellationToken>());
    }

    private void PrepararUsuario(string? conta)
    {
        _cenario.Usuario.Cpf.Returns(_cpf.Valor);
        _cenario.Usuario.UserId.Returns(conta);
    }

    private async Task NaoLeuNemGravouAsync()
    {
        await _cenario.Consultas.DidNotReceiveWithAnyArgs().ObterPorIdECpfEContaAsync(default, default!, default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}

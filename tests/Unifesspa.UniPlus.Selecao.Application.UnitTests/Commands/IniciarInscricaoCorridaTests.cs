namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IniciarInscricaoCorridaTests
{
    [Fact]
    public async Task Handle_ColisaoComMesmaConta_DevolveVencedora()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        IniciarInscricaoCommandHandlerTests.Cenario cenario = IniciarInscricaoCommandHandlerTests.MontarCriacao(cpf);
        Inscricao vencedora = Inscricao.Iniciar(IniciarInscricaoCommandHandlerTests.ProcessoId, cpf, "conta-1", "https://issuer",
            cenario.Versao.Id, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        PrepararVencedora(cenario, cpf, vencedora);
        IUnitOfWork unit = ComColisao();
        Result<InscricaoDto> resultado = await IniciarInscricaoCommandHandlerTests.Iniciar(cenario, cpf,
            new RelogioFixo(IniciarInscricaoCommandHandlerTests.DentroDoPeriodo), unitOfWork: unit);
        resultado.Value!.Id.Should().Be(vencedora.Id);
        unit.Received(1).DescartarAlteracoesNaoSalvas();
        await cenario.Consultas.Received(1).ObterPorIdECpfEContaAsync(vencedora.Id, cpf, "conta-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ColisaoComOutraConta_RecusaSemLerVencedora()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        IniciarInscricaoCommandHandlerTests.Cenario cenario = IniciarInscricaoCommandHandlerTests.MontarCriacao(cpf);
        Inscricao vencedora = Inscricao.Iniciar(IniciarInscricaoCommandHandlerTests.ProcessoId, cpf, "conta-outra", "https://issuer",
            cenario.Versao.Id, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        PrepararVencedora(cenario, cpf, vencedora);
        IUnitOfWork unit = ComColisao();
        Result<InscricaoDto> resultado = await IniciarInscricaoCommandHandlerTests.Iniciar(cenario, cpf,
            new RelogioFixo(IniciarInscricaoCommandHandlerTests.DentroDoPeriodo), unitOfWork: unit);
        resultado.Error!.Code.Should().Be("Inscricao.DonoDivergente");
        unit.Received(1).DescartarAlteracoesNaoSalvas();
        await cenario.Consultas.DidNotReceiveWithAnyArgs().ObterPorIdECpfEContaAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Handle_ColisaoSemVencedora_RecusaCorridaInconsistente()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        IniciarInscricaoCommandHandlerTests.Cenario cenario = IniciarInscricaoCommandHandlerTests.MontarCriacao(cpf);
        IUnitOfWork unit = ComColisao();
        Result<InscricaoDto> resultado = await IniciarInscricaoCommandHandlerTests.Iniciar(cenario, cpf,
            new RelogioFixo(IniciarInscricaoCommandHandlerTests.DentroDoPeriodo), unitOfWork: unit);
        resultado.Error!.Code.Should().Be("Inscricao.CorridaInconsistente");
        unit.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static void PrepararVencedora(IniciarInscricaoCommandHandlerTests.Cenario cenario, Cpf cpf, Inscricao vencedora)
    {
        string conta = vencedora.Titular.ContaId;
        cenario.Consultas.ObterDonoDaAtivaPorProcessoECpfAsync(IniciarInscricaoCommandHandlerTests.ProcessoId, cpf, Arg.Any<CancellationToken>())
            .Returns((DonoDaInscricao?)null, new DonoDaInscricao(vencedora.Id, conta));
        cenario.Consultas.ObterPorIdECpfEContaAsync(vencedora.Id, cpf, conta, Arg.Any<CancellationToken>()).Returns(vencedora);
    }

    private static IUnitOfWork ComColisao()
    {
        IUnitOfWork unit = Substitute.For<IUnitOfWork>();
        unit.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new DbUpdateException("colisão", new ViolacaoUnica())));
        return unit;
    }

    private sealed class ViolacaoUnica : Exception
    {
        public string SqlState { get; } = "23505";
        public string ConstraintName { get; } = "ux_inscricoes_processo_cpf_indice";
    }
}

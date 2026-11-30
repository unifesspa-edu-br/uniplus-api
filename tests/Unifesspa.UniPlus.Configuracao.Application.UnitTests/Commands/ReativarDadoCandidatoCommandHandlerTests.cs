namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class ReativarDadoCandidatoCommandHandlerTests
{
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private static DadoCandidato Declarado() =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("OPTOU", "Optou", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Enquadramento na reserva de vagas.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    [Fact(DisplayName = "Dado desativado é reativado e a alteração é gravada")]
    public async Task Handle_DadoDesativado_ReativaEGrava()
    {
        DadoCandidato dado = Declarado();
        dado.Desativar();
        _dados.ObterPorIdAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);

        Result resultado = await ReativarDadoCandidatoCommandHandler.Handle(
            new ReativarDadoCandidatoCommand(dado.Id), _dados, _unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        dado.Ativo.Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Dado já ativo é recusado com JaAtivo e nada é gravado")]
    public async Task Handle_DadoJaAtivo_RecusaSemGravar()
    {
        DadoCandidato dado = Declarado();
        _dados.ObterPorIdAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);

        Result resultado = await ReativarDadoCandidatoCommandHandler.Handle(
            new ReativarDadoCandidatoCommand(dado.Id), _dados, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.JaAtivo);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}

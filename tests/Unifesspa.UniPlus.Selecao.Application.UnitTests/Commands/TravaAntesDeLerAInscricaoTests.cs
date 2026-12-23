namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Quem envia ou cancela a inscrição toma as travas do processo e do cálculo da classificação antes de ler qualquer coisa: com a trava
/// recusada, nada foi lido nem gravado.
/// </summary>
public sealed class TravaAntesDeLerAInscricaoTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly PrecondicaoIfMatch Precondicao = PrecondicaoIfMatch.DeTags(["qualquer"]);
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IConsultasDaInscricaoDoDono _consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();

    public TravaAntesDeLerAInscricaoTests()
    {
        _usuario.Cpf.Returns(PersonasDeTeste.KevinCarvalho.Valor);
        _processos.TravarParaMudarAInscricaoAsync(ProcessoId, Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());
    }

    [Fact(DisplayName = "O envio recusado pela trava não leu nem gravou nada")]
    public async Task Submeter_TravaRecusada_NaoLeNemGrava()
    {
        SubmissaoDeTeste submissao = new(_inscricoes, _processos, Substitute.For<IRegistroCodecsEnvelope>(), _unidade, _usuario) { Consultas = _consultas };

        Func<Task> enviar = () => submissao.SubmeterAsync(new(ProcessoId, null!, Precondicao));

        await DevePararNaTravaAsync(enviar);
    }

    [Fact(DisplayName = "O cancelamento recusado pela trava não leu nem gravou nada")]
    public async Task Cancelar_TravaRecusada_NaoLeNemGrava()
    {
        CancelamentoDaInscricaoPeloTitular cancelamento = new(
            new(_processos, Substitute.For<IRegistroCodecsEnvelope>(), DivulgacaoDeTeste.Fuso()), _inscricoes, _usuario, TimeProvider.System);

        Func<Task> cancelar = () => CancelarInscricaoCommandHandler.Handle(
            new(ProcessoId, null, Precondicao), _processos, new(_consultas, _usuario), cancelamento, _unidade, CancellationToken.None);

        await DevePararNaTravaAsync(cancelar);
    }

    private async Task DevePararNaTravaAsync(Func<Task> operacao)
    {
        await operacao.Should().ThrowAsync<TimeoutException>();
        _processos.ReceivedCalls().Should().ContainSingle();
        _consultas.ReceivedCalls().Should().BeEmpty();
        _inscricoes.ReceivedCalls().Should().BeEmpty();
        _unidade.ReceivedCalls().Should().BeEmpty();
    }
}

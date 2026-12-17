namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using AwesomeAssertions;

using Confluent.Kafka;

using NSubstitute;

using unifesspa.uniplus.autorizacao.registrodeacesso;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization.RegistroDeAcessoDeTeste;

/// <summary>
/// A porta que grava as duas entradas da consulta de conta sobre o registro restrito de acesso: o que cada chamada grava e
/// a falha de gravação, que sai como a do registro de acesso.
/// </summary>
public sealed class RegistroDaConsultaDeContaTests
{
    private readonly List<RegistroDecisaoAcesso> _gravados = [];
    private readonly IRegistroOperacionalRestrito _destino = Substitute.For<IRegistroOperacionalRestrito>();

    public RegistroDaConsultaDeContaTests() =>
        _destino.RegistrarAsync(Arg.Do<IReadOnlyList<RegistroDecisaoAcesso>>(_gravados.AddRange), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

    [Fact(DisplayName = "O início e o final gravam uma entrada cada, da mesma execução e com chaves distintas")]
    public async Task InicioEFinal_UmaEntradaCadaComChavesDistintas()
    {
        RegistroDaConsultaDeConta porta = new(_destino);
        RegistroDecisaoAcesso decisao = Registro(resourceId: Guid.CreateVersion7());

        await porta.RegistrarInicioAsync(decisao, default);
        await porta.RegistrarFinalAsync(decisao, SituacaoDaBuscaDeConta.Encontrada, null, default);

        _gravados.Select(static r => r.ConsultaDeConta!.Momento).Should().Equal(MomentoDaConsultaDeConta.Inicio, MomentoDaConsultaDeConta.Final);
        _gravados.Select(static r => r.ExecucaoId).Should().OnlyContain(execucao => execucao == Execucao);
        _gravados[0].Chave.Should().NotBe(_gravados[1].Chave);
        await _destino.Received(2).RegistrarAsync(Arg.Is<IReadOnlyList<RegistroDecisaoAcesso>>(l => l.Count == 1), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A recusa anterior à busca grava só a entrada final, com a banca solicitada e sem recurso")]
    public async Task RecusaAnteriorABusca_GravaSoAFinal()
    {
        Guid solicitada = Guid.CreateVersion7();

        await new RegistroDaConsultaDeConta(_destino).RegistrarFinalAsync(
            Registro(resultado: ResultadoDoAcesso.Negado), SituacaoDaBuscaDeConta.BuscaNaoExecutada, solicitada, default);

        RegistroDecisaoAcesso gravado = _gravados.Should().ContainSingle().Subject;
        (gravado.ResourceId, gravado.ConsultaDeConta!.BancaSolicitadaId, gravado.Permitido).Should()
            .Be(((Guid?)null, (Guid?)solicitada, false));
    }

    [Fact(DisplayName = "A decisão negada não grava a entrada de início")]
    public async Task InicioComDecisaoNegada_NaoGrava()
    {
        Func<Task> acao = () => new RegistroDaConsultaDeConta(_destino).RegistrarInicioAsync(Registro(resultado: ResultadoDoAcesso.Negado), default);

        await acao.Should().ThrowAsync<InvalidOperationException>();
        _gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "A falha do registro de acesso sai da porta como falha de gravação, no início e no final")]
    public async Task FalhaDoDestino_SaiComoFalhaDeGravacao()
    {
        IRegistroOperacionalRestrito comFalha = Substitute.For<IRegistroOperacionalRestrito>();
        comFalha.RegistrarAsync(Arg.Any<IReadOnlyList<RegistroDecisaoAcesso>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RegistroDeAcessoNaoGravadoException()));
        RegistroDaConsultaDeConta porta = new(comFalha);

        Func<Task> inicio = () => porta.RegistrarInicioAsync(Registro(), default);
        Func<Task> final = () => porta.RegistrarFinalAsync(Registro(), SituacaoDaBuscaDeConta.FalhaNaBusca, null, default);

        await inicio.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await final.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "O produtor do Kafka que não confirma faz a porta lançar a falha de gravação, e nada fica gravado")]
    public async Task ProdutorQueFalha_FalhaDeGravacao()
    {
        IProducer<string, byte[]> produtor = Substitute.For<IProducer<string, byte[]>>();
        produtor.ProduceAsync(Arg.Any<string>(), Arg.Any<Message<string, byte[]>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DeliveryResult<string, byte[]>>(new KafkaException(new Error(ErrorCode.Local_MsgTimedOut))));
        using RegistroDeAcessoKafka kafka = new(
            () => produtor, new SerializadorDoLoteDeTeste(), "topico", TimeSpan.FromSeconds(1), TimeProvider.System);

        Func<Task> acao = () => new RegistroDaConsultaDeConta(kafka).RegistrarInicioAsync(Registro(), default);

        await acao.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }
}

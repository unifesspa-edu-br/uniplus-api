namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A situação de quem ainda não foi convocado, consultada na hora.</summary>
public sealed class ConsultaDoVinculoDasInscricoesTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Fernanda = Guid.CreateVersion7();
    private static readonly Guid Kevin = Guid.CreateVersion7();

    private readonly ICpfsDasInscricoes _cpfs = Substitute.For<ICpfsDasInscricoes>();
    private readonly IConsultaDoVinculoAtivo _academico = Substitute.For<IConsultaDoVinculoAtivo>();

    public ConsultaDoVinculoDasInscricoesTests() =>
        ComCpfs(new() { [Fernanda] = PersonasDeTeste.FernandaDrumond, [Kevin] = PersonasDeTeste.KevinCarvalho });

    [Fact(DisplayName = "Cada inscrição recebe a resposta da pessoa dela")]
    public async Task Consultar_ComResposta_SituacaoDeCadaUma()
    {
        Responder(new VinculosObtidos(new Dictionary<Cpf, bool>
        {
            [PersonasDeTeste.FernandaDrumond] = true,
            [PersonasDeTeste.KevinCarvalho] = false,
        }));

        (await ConsultarAsync()).Should().BeEquivalentTo(new Dictionary<Guid, SituacaoDoVinculoAtivo>
        {
            [Fernanda] = SituacaoDoVinculoAtivo.ComVinculo,
            [Kevin] = SituacaoDoVinculoAtivo.SemVinculo,
        });
    }

    [Fact(DisplayName = "Sem resposta do sistema acadêmico, todas aparecem como não verificadas, nunca como sem vínculo")]
    public async Task Consultar_SemResposta_Pendente()
    {
        Responder(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada));

        (await ConsultarAsync()).Values.Should().HaveCount(2).And.OnlyContain(static s => s == SituacaoDoVinculoAtivo.Pendente);
    }

    [Fact(DisplayName = "A inscrição sem CPF é erro de programa: nada é consultado, e a mensagem não a identifica")]
    public async Task Consultar_InscricaoSemCpf_LancaSemConsultar()
    {
        ComCpfs(new() { [Fernanda] = PersonasDeTeste.FernandaDrumond });

        (await FluentActions.Awaiting(ConsultarAsync).Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Be("Há inscrição sem o CPF no processo informado.");
        _academico.ReceivedCalls().Should().BeEmpty();
    }

    private Task<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>> ConsultarAsync() =>
        new ConsultaDoVinculoDasInscricoes(_cpfs, new(_academico, TimeProvider.System))
            .ConsultarAsync(Processo, [Fernanda, Kevin], CancellationToken.None);

    private void ComCpfs(Dictionary<Guid, Cpf> cpfs) =>
        _cpfs.LerAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(cpfs);

    private void Responder(ResultadoDaConsultaDoVinculo resposta) =>
        _academico.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>()).Returns(resposta);
}

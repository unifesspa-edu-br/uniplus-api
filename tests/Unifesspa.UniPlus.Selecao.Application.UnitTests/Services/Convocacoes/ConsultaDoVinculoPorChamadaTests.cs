namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se guarda quando o sistema acadêmico responde só por parte das pessoas da chamada.</summary>
public sealed class ConsultaDoVinculoPorChamadaTests
{
    [Fact(DisplayName = "Só quem teve resposta é guardado; quem ficou sem ela não vira sem vínculo")]
    public async Task Verificar_RespostaDeParte_GuardaSoARespondida()
    {
        IReadOnlyDictionary<Guid, bool>? guardadas = null;
        IConsultasDeVinculoRepository repositorio = Substitute.For<IConsultasDeVinculoRepository>();
        await repositorio.GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Do<IReadOnlyDictionary<Guid, bool>>(lidas => guardadas = lidas),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        Dictionary<Guid, Cpf> pessoas = CpfsFicticios.Sequencia(IConsultaDoVinculoAtivo.MaximoDeCpfs + 1)
            .ToDictionary(static _ => Guid.CreateVersion7());

        await new ConsultaDoVinculoPorChamada(new(RespondendoSoOGrupoCheio(), TimeProvider.System), repositorio, TimeProvider.System)
            .VerificarAsync(new("habilitacao", 1), pessoas, CancellationToken.None);

        guardadas!.Keys.Should().BeEquivalentTo(pessoas.Keys.Take(IConsultaDoVinculoAtivo.MaximoDeCpfs));
        guardadas.Values.Should().OnlyContain(static possui => possui);
    }

    [Fact(DisplayName = "A parte respondida é guardada uma única vez depois das consultas")]
    public async Task VerificarComReducao_RespostaDeParte_GuardaUmaVez()
    {
        Dictionary<Guid, Cpf> pessoas = CpfsFicticios.Sequencia(4).ToDictionary(static _ => Guid.CreateVersion7());
        IConsultaDoVinculoAtivo academico = RespondendoAposReducao();
        IConsultasDeVinculoRepository repositorio = Substitute.For<IConsultasDeVinculoRepository>();

        await new ConsultaDoVinculoPorChamada(new(academico, TimeProvider.System), repositorio, TimeProvider.System)
            .VerificarComReducaoAsync(new("habilitacao", 1), pessoas, CancellationToken.None);

        await repositorio.Received(1).GuardarAsync(Arg.Any<ChamadaDaVerificacao>(),
            Arg.Is<IReadOnlyDictionary<Guid, bool>>(r => r.Count == 2), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        ConsultaAntesDaGravacao(academico, repositorio);
    }

    private static void ConsultaAntesDaGravacao(IConsultaDoVinculoAtivo academico, IConsultasDeVinculoRepository repositorio)
    {
        Received.InOrder(() =>
        {
            _ = academico.ConsultarAsync(Arg.Is<IReadOnlyCollection<Cpf>>(g => g.Count == 2), Arg.Any<CancellationToken>());
            _ = repositorio.GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyDictionary<Guid, bool>>(),
                Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        });
    }

    private static IConsultaDoVinculoAtivo RespondendoAposReducao()
    {
        IConsultaDoVinculoAtivo academico = Substitute.For<IConsultaDoVinculoAtivo>();
        academico.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>()).Returns(static chamada =>
            chamada.Arg<IReadOnlyCollection<Cpf>>().Count == 4 ? new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.RespostaInesperada)
                : new VinculosObtidos(chamada.Arg<IReadOnlyCollection<Cpf>>().ToDictionary(static cpf => cpf, static _ => true)));
        return academico;
    }

    private static IConsultaDoVinculoAtivo RespondendoSoOGrupoCheio()
    {
        IConsultaDoVinculoAtivo academico = Substitute.For<IConsultaDoVinculoAtivo>();
        academico.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>()).Returns(static chamada =>
            chamada.Arg<IReadOnlyCollection<Cpf>>().Count == IConsultaDoVinculoAtivo.MaximoDeCpfs
                ? new VinculosObtidos(chamada.Arg<IReadOnlyCollection<Cpf>>().ToDictionary(static cpf => cpf, static _ => true))
                : new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada));
        return academico;
    }
}

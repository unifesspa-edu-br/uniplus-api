namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class AcoesDaSessaoTests
{
    [Fact]
    public void Acoes_PresencialAntesDoInicio_PermiteTudo()
    {
        AcoesDaSessao acoes = new SessaoAgendadaBuilder().Presencial().Build().Acoes([Guid.NewGuid()], PrimeiroDia, SituacaoParaRemarcar.Livre, Agora);
        Motivos(acoes).Should().OnlyContain(motivo => motivo == null);
        acoes.AlterarDados.Permitida.Should().BeTrue();
    }

    [Fact]
    public void Acoes_VideoconferenciaQueJaTeveAlguem_SoNaoPermiteIncluirPessoaNova() =>
        Motivos(new SessaoAgendadaBuilder().Build().Acoes([Guid.NewGuid()], PrimeiroDia, SituacaoParaRemarcar.Livre, Agora))
            .Should().Equal(null, SessaoDaBancaErrors.SalaDeOutraPessoa().Message, null);

    [Fact]
    public void Acoes_DuranteASessao_NaoPermiteNenhuma()
    {
        AcoesDaSessao acoes = new SessaoAgendadaBuilder().Build().Acoes([Guid.NewGuid()], PrimeiroDia, SituacaoParaRemarcar.Livre, Termino);
        Motivos(acoes).Should().Equal(SessaoDaBancaErrors.EmAndamento().Message,
            SessaoDaBancaErrors.JaComecouParaIncluir().Message, SessaoDaBancaErrors.SessaoDeOrigemEmAndamento().Message);
        acoes.AlterarDados.Permitida.Should().BeFalse();
    }

    [Fact]
    public void Acoes_DepoisDoTermino_PermiteAlterarOsDadosEPassarPessoas() =>
        Motivos(new SessaoAgendadaBuilder().Build().Acoes([Guid.NewGuid()], PrimeiroDia, SituacaoParaRemarcar.Livre, Termino.AddMicroseconds(1)))
            .Should().Equal(null, SessaoDaBancaErrors.JaComecouParaIncluir().Message, null);

    [Fact]
    public void Acoes_EnvioProrrogado_NaoPermiteIncluirEIndicaQuePrecisaRemarcar()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        PrimeiroDiaPermitido prorrogado = PrimeiroDiaDepoisDe(Inicio);
        sessao.Acoes([], prorrogado, SituacaoParaRemarcar.Livre, Agora).IncluirParticipantes.Motivo.Should().Be(SessaoDaBancaErrors.AntesDoDiaPermitido(prorrogado.Dia).Message);
        sessao.PrecisaRemarcar(prorrogado).Should().BeTrue();
        sessao.PrecisaRemarcar(PrimeiroDia).Should().BeFalse();
    }

    private static string?[] Motivos(AcoesDaSessao acoes) =>
        [acoes.AlterarDados.Motivo, acoes.IncluirParticipantes.Motivo, acoes.PassarParticipantes.Motivo];
}

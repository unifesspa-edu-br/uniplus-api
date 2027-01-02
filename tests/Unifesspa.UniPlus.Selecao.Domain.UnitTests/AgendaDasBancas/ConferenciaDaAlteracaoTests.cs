namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class ConferenciaDaAlteracaoTests
{
    [Fact]
    public void Conferir_PedidoIgualASessao_RecusaPorNaoHaverMudanca() =>
        Recusas(new SessaoAgendadaBuilder()).Should().Equal((null, SessaoDaBancaErrorCodes.SemAlteracao));

    [Fact]
    public void Conferir_PedidoIgualDuranteASessao_SomaAsRecusas() =>
        Recusas(new SessaoAgendadaBuilder(), Inicio).Should().Equal((null, SessaoDaBancaErrorCodes.JaIniciada), (null, SessaoDaBancaErrorCodes.SemAlteracao));

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(30)]
    public void Conferir_DadosDuranteASessao_SomaAsRecusas(int minutosDepoisDoInicio)
    {
        SessaoAgendadaBuilder pedido = new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Inicio).ComLocal(Local);
        Recusas(pedido, Inicio.AddMinutes(minutosDepoisDoInicio)).Should().Equal(("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public void Conferir_DadosDepoisDoTermino_Aceita() =>
        Conferir(new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Termino.AddDays(1)), Termino.AddMicroseconds(1)).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_VariasConferenciasIndependentes_DevolveTodasNaOrdem()
    {
        DateTimeOffset vespera = InstanteEmBelem.Em(2027, 2, 2, 9);
        Recusas(new SessaoAgendadaBuilder().Das(vespera, vespera).ComLocal(Local)).Should().Equal(
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public void Conferir_InicioNoPassado_NaoConfereOPrimeiroDia() =>
        Recusas(new SessaoAgendadaBuilder().Das(Agora.AddDays(-1), Termino)).Should().Equal(("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido));

    [Fact]
    public void Conferir_SemTermino_SomaLocalESessaoEmAndamento()
    {
        FieldError semTermino = new("termino", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o término."));
        SessaoPedida pedida = new SessaoAgendadaBuilder().Das(Inicio, null).ComLocal(Local).Pedida();
        Sessao().ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [semTermino], Inicio).Errors.Select(Resumo)
            .Should().Equal(("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("termino", CodigosDeValidacao.Obrigatorio),
                ("local", SessaoDaBancaErrorCodes.AcessoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public void Conferir_InicioAlteradoParaOPassadoDuranteASessao_SomaAsRecusas() =>
        Recusas(new SessaoAgendadaBuilder().Das(Agora.AddDays(-1), Termino), Inicio).Should().Equal(
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada));

    [Fact]
    public void Conferir_SomenteLocalDepoisDoTermino_NaoExigeRemarcacao()
    {
        SessaoAgendada presencial = new SessaoAgendadaBuilder().Presencial().Build();
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        presencial.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.Impedida, false), [], Termino.AddMinutes(1))
            .IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_HorarioELocalAlterados_SomaImpedimentoAoLocal()
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().Das(Inicio.AddDays(1), Termino.AddDays(1)).ComLocal(Local).Pedida();
        Sessao().ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.Impedida, false), [], Agora).Errors.Select(Resumo)
            .Should().Equal(("local", SessaoDaBancaErrorCodes.AcessoInvalido), (null, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
    }

    [Fact]
    public void Alterar_PresencialSoOHorario_MantemOLocalDaSessao()
    {
        SessaoAgendada presencial = new SessaoAgendadaBuilder().Presencial().Build();
        SessaoPedida pedida = new SessaoAgendadaBuilder().Das(Inicio.AddHours(1), Termino.AddHours(1)).Pedida();

        presencial.Alterar(presencial.ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [], Agora).Value!, motivoDaRemarcacao: null, autor: null, []);

        (presencial.IniciaEm, presencial.Local).Should().Be((Inicio.AddHours(1), Local));
    }

    [Fact]
    public void Conferir_PresencialSemOLocalENoMesmoHorario_RecusaPorNaoHaverMudanca()
    {
        SessaoAgendada presencial = new SessaoAgendadaBuilder().Presencial().Build();

        presencial.ConferirAlteracao(new SessaoAgendadaBuilder().Pedida(), RegrasCompletas, SemRegistro, [], Agora).Errors.Select(Resumo)
            .Should().Equal((null, SessaoDaBancaErrorCodes.SemAlteracao));
    }

    private static SessaoAgendada Sessao() => new SessaoAgendadaBuilder().Build();

    private static Result<AlteracaoConferida> Conferir(SessaoAgendadaBuilder pedido, DateTimeOffset agora) =>
        Sessao().ConferirAlteracao(pedido.Pedida(), RegrasCompletas, SemRegistro, [], agora);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(SessaoAgendadaBuilder pedido, DateTimeOffset? agora = null) =>
        Conferir(pedido, agora ?? Agora).Errors.Select(Resumo);

    private static (string? Campo, string Codigo) Resumo(FieldError recusa) => (recusa.Field, recusa.Error.Code);
}

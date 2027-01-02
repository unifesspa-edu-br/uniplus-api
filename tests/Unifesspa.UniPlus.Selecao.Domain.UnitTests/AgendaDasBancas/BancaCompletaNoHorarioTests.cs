namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class BancaCompletaNoHorarioTests
{
    private static readonly ComposicaoDeclarada Declarada = new(3, 3, 1, true, false);

    [Theory]
    [InlineData(2, true, "falta 1 titular")]
    [InlineData(1, true, "faltam 2 titulares")]
    [InlineData(3, false, "falta quem exerça a presidência")]
    [InlineData(1, false, "faltam 2 titulares e falta quem exerça a presidência")]
    [InlineData(0, false, "faltam 3 titulares e falta quem exerça a presidência")]
    public void Agendar_ComposicaoIncompleta_RecusaComTexto(int quantidade, bool presidencia, string falta)
    {
        Result<AgendamentoConferido> resultado = Agendar(Composicao(quantidade, presidencia));
        FieldError erro = resultado.Errors.Single();
        erro.Field.Should().Be("inicio");
        erro.Error.Code.Should().Be(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
        erro.Error.Message.Should().Be($"Nesse horário, a banca fica incompleta: {falta}. Complete a composição da banca ou escolha outro horário.");
    }

    [Fact]
    public void Agendar_ComposicaoCompleta_Aceita() => Agendar(Composicao(3, true)).IsSuccess.Should().BeTrue();

    [Fact]
    public void Agendar_DesignacaoTerminaDuranteASessao_Recusa() =>
        Agendar(Composicao(3, true, Inicio.AddMinutes(15))).Errors.Select(static erro => erro.Error.Code)
            .Should().Contain(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);

    [Fact]
    public void Agendar_DesignacaoTerminaComASessao_Aceita() =>
        Agendar(Composicao(3, true, Termino)).IsSuccess.Should().BeTrue();

    [Fact]
    public void Agendar_DesignacaoTerminaUmMinutoAntes_Recusa() =>
        Agendar(Composicao(3, true, Termino.AddMinutes(-1))).Errors.Select(static erro => erro.Error.Code)
            .Should().Contain(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);

    [Fact]
    public void Agendar_SucessoraComecaNoFimDaDesignacao_MantemCobertura()
    {
        DateTimeOffset troca = Inicio.AddMinutes(15);
        ComposicaoDaBanca anterior = Composicao(3, true, troca);
        DesignacaoNaBanca sucessora = DesignacaoNaBanca.Criar(Banca.BancaId, new("emissor-de-teste", "sucessora"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, troca, null);
        sucessora.Designar(Guid.NewGuid(), Guid.NewGuid(), Autor, Agora.AddDays(-1));
        Agendar(new(Banca.BancaId, [.. anterior.Designacoes, sucessora], [])).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Agendar_SuplenteEmExercicio_ConfereCobertura(bool cobreTodaSessao)
    {
        ComposicaoDaBanca anterior = Composicao(3, true);
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(Banca.BancaId, new("emissor-de-teste", "suplente"),
            TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Agora, cobreTodaSessao ? null : Inicio.AddMinutes(15));
        suplente.Designar(Guid.NewGuid(), Guid.NewGuid(), Autor, Agora);
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(Banca.BancaId, anterior.Designacoes[1].Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Inicio, Termino), Autor, TextoSensivelCifrado.Reidratar([1]), Agora);
        Result<AgendamentoConferido> resultado = Agendar(new(Banca.BancaId, [.. anterior.Designacoes, suplente], [substituicao]));
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            cobreTodaSessao ? [] : [SessaoDaBancaErrorCodes.BancaIncompletaNoHorario]);
    }

    [Fact]
    public void Agendar_InicioNoPassadoEBancaVazia_RecusaSomentePeriodo()
    {
        SessaoAgendadaBuilder pedido = new SessaoAgendadaBuilder().Das(Agora.AddHours(-1), Agora.AddHours(1));
        Agendar(Composicao(0, false), pedido).Errors.Select(static erro => erro.Error.Code)
            .Should().Equal(SessaoDaBancaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void Alterar_InicioNoPassadoEBancaVazia_RecusaSomentePeriodo()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        SessaoPedida pedido = new SessaoAgendadaBuilder().Das(Agora.AddHours(-1), Agora.AddHours(1)).Pedida();
        sessao.ConferirAlteracao(pedido, Regras(Composicao(0, false)), SemRegistro, [], Agora).Errors
            .Select(static erro => erro.Error.Code).Should().Equal(SessaoDaBancaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void Agendar_PeriodoSemTermino_NaoConfereComposicao()
    {
        SessaoAgendadaBuilder pedido = new SessaoAgendadaBuilder().Das(Inicio, null);
        FieldError semTermino = new("termino", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o término."));
        Agendar(Composicao(0, false), pedido, [semTermino]).Errors.Select(static erro => erro.Error.Code)
            .Should().NotContain(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
    }

    [Fact]
    public void Agendar_PeriodoInvertido_NaoConfereComposicao()
    {
        SessaoAgendadaBuilder pedido = new SessaoAgendadaBuilder().Das(Termino, Inicio);
        Agendar(Composicao(0, false), pedido).Errors.Select(static erro => erro.Error.Code)
            .Should().NotContain(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Incluir_ComposicaoAtual_ConfereCobertura(bool completa)
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        AvaliacaoNaAgenda pessoa = Avaliacao();
        Result<InclusaoConferida> resultado = sessao.ConferirInclusao(SemMotivo([Pedido(pessoa)]), [pessoa],
            Regras(Composicao(completa ? 3 : 0, completa)), [], [], Agora);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            completa ? [] : [(null, SessaoDaBancaErrorCodes.BancaIncompletaNoHorario)]);
    }

    [Fact]
    public void Agendar_RecusasIndependentes_SomaNaOrdem()
    {
        AvaliacaoNaAgenda pessoa = Avaliacao() with { ChamadaId = Guid.NewGuid() };
        RegrasDaChamada regras = Regras(Composicao(0, false)) with { PrimeiroDia = PrimeiroDiaDepoisDe(Inicio) };
        Result<AgendamentoConferido> resultado = SessaoAgendada.ConferirAgendamento(Banca, new SessaoAgendadaBuilder().Pedida(),
            SemMotivo([Pedido(pessoa)]), [pessoa], regras, [], Agora);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(SessaoDaBancaErrorCodes.ParticipanteForaDaChamada,
            SessaoDaBancaErrorCodes.AntesDoDiaPermitido, SessaoDaBancaErrorCodes.BancaIncompletaNoHorario);
    }

    [Fact]
    public void Alterar_SomenteLocalComBancaIncompleta_Aceita()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        SessaoPedida pedido = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        sessao.ConferirAlteracao(pedido, Regras(Composicao(0, false)), SemRegistro, [], Agora).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Alterar_HorarioComBancaIncompleta_Recusa()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        SessaoPedida pedido = new SessaoAgendadaBuilder().Das(Inicio.AddHours(1), Termino.AddHours(1)).Pedida();
        sessao.ConferirAlteracao(pedido, Regras(Composicao(0, false)), SemRegistro, [], Agora).Errors
            .Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(("inicio", SessaoDaBancaErrorCodes.BancaIncompletaNoHorario));
    }

    private static Result<AgendamentoConferido> Agendar(ComposicaoDaBanca composicao, SessaoAgendadaBuilder? pedido = null,
        IReadOnlyList<FieldError>? recusas = null)
    {
        AvaliacaoNaAgenda pessoa = Avaliacao();
        return SessaoAgendada.ConferirAgendamento(Banca, (pedido ?? new SessaoAgendadaBuilder()).Pedida(),
            SemMotivo([Pedido(pessoa)]), [pessoa], Regras(composicao), recusas ?? [], Agora);
    }

    private static RegrasDaChamada Regras(ComposicaoDaBanca composicao) =>
        new SessaoAgendadaBuilder().Regras() with { Banca = new(composicao, Declarada) };

    private static ComposicaoDaBanca Composicao(int quantidade, bool presidencia, DateTimeOffset? fim = null)
    {
        List<DesignacaoNaBanca> designacoes = [];
        for (int indice = 0; indice < quantidade; indice++)
        {
            PessoaDaBanca pessoa = new("emissor-de-teste", $"pessoa-{indice}");
            FuncaoNaBanca funcao = presidencia && indice == 0 ? FuncaoNaBanca.Presidencia : FuncaoNaBanca.Integrante;
            DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Banca.BancaId, pessoa, TitularidadeNaBanca.Titular, funcao,
                Agora.AddDays(-1), indice == 0 ? fim : null);
            designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autor, Agora.AddDays(-1));
            designacoes.Add(designacao);
        }
        return new(Banca.BancaId, designacoes, []);
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhaDaEntrevistaTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta");
    private static PrimeiroDiaPermitido PrimeiroDia => PrimeiroDiaPermitido.DepoisDoEnvio(Agora.AddDays(-1), TimeZoneInfo.Utc);

    [Fact]
    public void Escolher_ComHorariosGuardadosEMudancaNaComposicao_MantemSequenciaEscolhidaDoZero()
    {
        List<BancaParaEntrevista> bancas = [BancaComSubstituicao(), Banca(ocupadas: [new(Agora, Agora.AddMinutes(20))]), Banca()];
        List<BancaParaEntrevista> comparacao = [.. bancas];
        TrabalhoDasBancas trabalho = new(TimeSpan.FromMinutes(10), bancas.ToDictionary(b => b.Id,
            b => (IReadOnlyList<PeriodoDeTrabalho>)[new(Agora, Agora.AddHours(8))]));
        Dictionary<Guid, EntrevistaEscolhida?> horarios = [];
        for (int i = 0; i < 60; i++)
        {
            EscolhaDaEntrevista guardada = EscolhaDaEntrevista.Escolher(Agora, PrimeiroDia, trabalho, bancas, horarios);
            EscolhaDaEntrevista novamente = EscolhaDaEntrevista.Escolher(Agora, PrimeiroDia, trabalho, comparacao);
            guardada.Entrevista.Should().NotBeNull().And.Be(novamente.Entrevista);
            Ocupar(bancas, guardada.Entrevista!);
            Ocupar(comparacao, novamente.Entrevista!);
            horarios.Remove(guardada.Entrevista!.BancaId);
        }
    }

    private static void Ocupar(List<BancaParaEntrevista> bancas, EntrevistaEscolhida escolha)
    {
        int indice = bancas.FindIndex(b => b.Id == escolha.BancaId);
        BancaParaEntrevista banca = bancas[indice];
        bancas[indice] = banca with
        {
            PessoasDaChamada = banca.PessoasDaChamada + 1,
            SessoesOcupadas = [.. banca.SessoesOcupadas, new(escolha.Inicio, escolha.Fim)]
        };
    }

    private static BancaParaEntrevista BancaComSubstituicao()
    {
        Guid id = Guid.NewGuid();
        DesignacaoNaBanca titular = DesignacaoNaBanca.Criar(id, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Agora.AddDays(-1));
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(id, new("emissor", "outra"), TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Agora.AddDays(-1));
        titular.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa, Agora.AddDays(-1));
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(id, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Agora.AddHours(2), Agora.AddHours(3)), Pessoa, TextoSensivelCifrado.Reidratar([1]), Agora);
        return new(id, new(id, [titular, suplente], [substituicao]), null, 0, [new(Agora, Agora.AddMinutes(30))]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public void Escolher_AgoraExatoOuComSegundos_ComecaNoMinutoSeguinte(int segundos)
    {
        BancaParaEntrevista banca = Banca();
        EscolhaDaEntrevista resultado = Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1)), Agora.AddSeconds(segundos));
        resultado.Entrevista!.Inicio.Should().Be(Agora.AddMinutes(1));
    }

    [Fact]
    public void Escolher_HorariosDiferentes_PrefereOMaisCedoMesmoComMaisPessoas()
    {
        BancaParaEntrevista primeira = Banca(pessoas: 3);
        BancaParaEntrevista segunda = Banca();
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = Periodos(primeira, Agora, Agora.AddHours(1));
        periodos.Add(segunda.Id, [new(Agora.AddMinutes(10), Agora.AddHours(1))]);
        Escolher([primeira, segunda], periodos).Entrevista!.BancaId.Should().Be(primeira.Id);
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    public void Escolher_MesmoInicio_UsaContagemEOrdem(int primeiraContagem, int segundaContagem, bool primeiraGanha)
    {
        BancaParaEntrevista primeira = Banca(pessoas: primeiraContagem);
        BancaParaEntrevista segunda = Banca(pessoas: segundaContagem);
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = Periodos(primeira, Agora, Agora.AddHours(1));
        periodos.Add(segunda.Id, [new(Agora, Agora.AddHours(1))]);
        Escolher([primeira, segunda], periodos).Entrevista!.BancaId.Should().Be(primeiraGanha ? primeira.Id : segunda.Id);
    }

    [Fact]
    public void Escolher_PrimeiroDiaNoFuso_EsperaOInicioDoDia()
    {
        TimeZoneInfo fuso = TimeZoneInfo.CreateCustomTimeZone("menos tres", TimeSpan.FromHours(-3), "menos tres", "menos tres");
        PrimeiroDiaPermitido dia = PrimeiroDiaPermitido.DepoisDoEnvio(Agora, fuso);
        BancaParaEntrevista banca = Banca();
        TrabalhoDasBancas trabalho = new(TimeSpan.FromMinutes(10), Periodos(banca, Agora, Agora.AddDays(2)));
        EscolhaDaEntrevista.Escolher(Agora, dia, trabalho, [banca]).Entrevista!.Inicio.Should().Be(new DateTimeOffset(2027, 2, 4, 3, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Escolher_SessaoOcupada_AdmiteInicioNoTermino()
    {
        BancaParaEntrevista banca = Banca(ocupadas: [new(Agora, Agora.AddMinutes(20))]);
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Entrevista!.Inicio.Should().Be(Agora.AddMinutes(20));
    }

    [Fact]
    public void Escolher_SessaoOcupadaTerminaComSegundos_ComecaNoMinutoCheioSeguinte()
    {
        BancaParaEntrevista banca = Banca(ocupadas: [new(Agora, Agora.AddMinutes(20).AddSeconds(30))]);
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Entrevista!.Inicio.Should().Be(Agora.AddMinutes(21));
    }

    [Fact]
    public void Escolher_DesignacaoComecaComSegundos_ComecaNoMinutoCheioSeguinte()
    {
        BancaParaEntrevista banca = Banca(inicio: Agora.AddMinutes(20).AddSeconds(30));
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Entrevista!.Inicio.Should().Be(Agora.AddMinutes(21));
    }

    [Fact]
    public void Escolher_PeriodoCurto_ProcuraNoPeriodoSeguinte()
    {
        BancaParaEntrevista banca = Banca();
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = new() { [banca.Id] = [new(Agora, Agora.AddMinutes(5)), new(Agora.AddHours(1), Agora.AddHours(2))] };
        Escolher([banca], periodos).Entrevista!.Inicio.Should().Be(Agora.AddHours(1));
    }

    [Fact]
    public void Escolher_ComposicaoComecaDepois_EsperaDesignacao()
    {
        BancaParaEntrevista banca = Banca(inicio: Agora.AddMinutes(15));
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Entrevista!.Inicio.Should().Be(Agora.AddMinutes(15));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    public void Escolher_ComposicaoTerminaDurante_Recusa(int minutos)
    {
        BancaParaEntrevista banca = Banca(fim: Agora.AddMinutes(minutos));
        EscolhaDaEntrevista resultado = Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1)));
        resultado.Entrevista.Should().BeNull();
        resultado.Motivos.Should().Contain(MotivoDaEsperaPorEntrevista.SemHorarioLivre);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    public void CompletaDurante_DesignacaoTerminaNaEntrevista_ConfereTodoOIntervalo(int minutos, bool completa)
    {
        BancaParaEntrevista banca = Banca(fim: Agora.AddMinutes(minutos));
        EscolhaDaEntrevista.CompletaDurante(banca.Composicao, banca.Declarada, Agora, Agora.AddMinutes(10))
            .Should().Be(completa);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false, MotivoParaRemarcarEntrevista.BancaIncompleta)]
    [InlineData(false, true, MotivoParaRemarcarEntrevista.EnvioProrrogado)]
    [InlineData(true, true, MotivoParaRemarcarEntrevista.BancaIncompleta, MotivoParaRemarcarEntrevista.EnvioProrrogado)]
    public void MotivosParaRemarcar_ComposicaoEPrazo_IdentificaCadaMotivo(bool incompleta, bool prorrogado,
        params MotivoParaRemarcarEntrevista[] esperados)
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        BancaParaEntrevista banca = Banca(fim: incompleta ? sessao.IniciaEm.AddMinutes(5) : null);
        PrimeiroDiaPermitido dia = prorrogado ? SessaoAgendadaBuilder.PrimeiroDiaDepoisDe(sessao.IniciaEm) : SessaoAgendadaBuilder.PrimeiroDia;
        EscolhaDaEntrevista.MotivosParaRemarcar(sessao, dia, banca.Composicao, banca.Declarada).Should().Equal(esperados);
    }

    [Fact]
    public void Escolher_SubstituicaoSemSuplenteEmExercicioDuranteEntrevista_EsperaTermino()
    {
        Guid id = Guid.NewGuid();
        DesignacaoNaBanca titular = DesignacaoNaBanca.Criar(id, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Agora.AddDays(-1));
        DesignacaoNaBanca suplente = DesignacaoNaBanca.Criar(id, new("emissor", "outra"), TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Agora.AddDays(-1));
        titular.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa, Agora.AddDays(-1));
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(id, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Agora.AddMinutes(5), Agora.AddMinutes(20)), Pessoa, TextoSensivelCifrado.Reidratar([1]), Agora);
        BancaParaEntrevista banca = new(id, new(id, [titular, suplente], [substituicao]), null, 0, []);
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Entrevista!.Inicio.Should().Be(Agora.AddMinutes(20));
    }

    [Fact]
    public void Escolher_SemDuracaoESemComposicao_InformaAmbosOsMotivos()
    {
        BancaParaEntrevista banca = Banca(vazia: true);
        TrabalhoDasBancas trabalho = new(null, Periodos(banca, Agora, Agora.AddHours(1)));
        EscolhaDaEntrevista.Escolher(Agora, PrimeiroDia, trabalho, [banca]).Motivos.Should().Equal(
            MotivoDaEsperaPorEntrevista.SemDuracaoNaAnalise, MotivoDaEsperaPorEntrevista.SemBancaCompleta);
    }

    [Fact]
    public void Escolher_ComDuracaoESemComposicao_InformaAmbosOsMotivos()
    {
        BancaParaEntrevista banca = Banca(vazia: true);
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Motivos.Should().Equal(
            MotivoDaEsperaPorEntrevista.SemBancaCompleta, MotivoDaEsperaPorEntrevista.SemHorarioLivre);
    }

    [Fact]
    public void Escolher_BancaCompletaSoNoPassado_InformaQueNaoHaBancaCompleta()
    {
        BancaParaEntrevista banca = Banca(fim: Agora.AddHours(-1));
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Motivos.Should().Contain(MotivoDaEsperaPorEntrevista.SemBancaCompleta);
    }

    [Fact]
    public void Escolher_BancaCompletaApenasDepoisDosPeriodos_InformaSomenteFaltaDeHorario()
    {
        BancaParaEntrevista banca = Banca(inicio: Agora.AddHours(2));
        Escolher([banca], Periodos(banca, Agora, Agora.AddHours(1))).Motivos.Should().Equal(MotivoDaEsperaPorEntrevista.SemHorarioLivre);
    }

    [Fact]
    public void Escolher_BancaSemPeriodo_EscolheOutra()
    {
        BancaParaEntrevista primeira = Banca();
        BancaParaEntrevista segunda = Banca();
        Escolher([primeira, segunda], Periodos(segunda, Agora, Agora.AddHours(1))).Entrevista!.BancaId.Should().Be(segunda.Id);
    }

    [Fact]
    public void Escolher_SegundaPessoaComHorarioOcupado_Aguarda()
    {
        BancaParaEntrevista banca = Banca();
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = Periodos(banca, Agora, Agora.AddMinutes(11));
        EntrevistaEscolhida primeira = Escolher([banca], periodos).Entrevista!;
        BancaParaEntrevista ocupada = banca with { SessoesOcupadas = [new(primeira.Inicio, primeira.Fim)] };
        Escolher([ocupada], periodos).Motivos.Should().Contain(MotivoDaEsperaPorEntrevista.SemHorarioLivre);
    }

    [Fact]
    public void Escolher_SegundaPessoaComContagemAtualizada_EscolheOutraBanca()
    {
        BancaParaEntrevista primeira = Banca();
        BancaParaEntrevista segunda = Banca();
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = Periodos(primeira, Agora, Agora.AddHours(1));
        periodos.Add(segunda.Id, [new(Agora, Agora.AddHours(1))]);
        Escolher([primeira, segunda], periodos).Entrevista!.BancaId.Should().Be(primeira.Id);
        Escolher([primeira with { PessoasDaChamada = 1 }, segunda], periodos).Entrevista!.BancaId.Should().Be(segunda.Id);
    }

    private static BancaParaEntrevista Banca(int pessoas = 0, DateTimeOffset? inicio = null, DateTimeOffset? fim = null,
        IReadOnlyList<PeriodoDeTrabalho>? ocupadas = null, bool vazia = false)
    {
        Guid id = Guid.NewGuid();
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(id, Pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, inicio ?? Agora.AddDays(-2), fim);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa, Agora.AddDays(-2));
        return new(id, new ComposicaoDaBanca(id, vazia ? [] : [designacao], []), null, pessoas, ocupadas ?? []);
    }

    private static Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> Periodos(BancaParaEntrevista banca, DateTimeOffset inicio, DateTimeOffset fim) =>
        new() { [banca.Id] = [new(inicio, fim)] };

    private static EscolhaDaEntrevista Escolher(IReadOnlyList<BancaParaEntrevista> bancas,
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos, DateTimeOffset? agora = null) =>
        EscolhaDaEntrevista.Escolher(agora ?? Agora, PrimeiroDia, new(TimeSpan.FromMinutes(10), periodos), bancas);
}

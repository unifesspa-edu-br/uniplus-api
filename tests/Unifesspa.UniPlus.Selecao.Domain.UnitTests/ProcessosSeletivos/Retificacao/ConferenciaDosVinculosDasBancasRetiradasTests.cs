namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;

public sealed class ConferenciaDosVinculosDasBancasRetiradasTests
{
    [Theory]
    [InlineData(0, "decisão da homologação das inscrições")]
    [InlineData(1, "parecer da classificação")]
    [InlineData(2, "apontamento de erro na classificação")]
    [InlineData(3, "publicação")]
    [InlineData(4, "envio ao INEP gerado")]
    [InlineData(5, "recebimento de recurso para julgar")]
    public void Conferir_TipoDeAto_RecusaBancaCorrespondente(int tipo, string descricao)
    {
        BancaRetirada banca = Retirada("avaliacao");
        HashSet<Guid> ids = [banca.Id];
        AtosDasBancas atos = new(
            tipo == 0 ? ids : [], tipo == 1 ? ids : [], tipo == 2 ? ids : [], tipo == 3 ? ids : [], tipo == 4 ? ids : [], new HashSet<Guid>(), tipo == 5 ? ids : []);
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, false, false) with { AtosDasBancas = atos });
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal((RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, banca.Ponteiro));
        recusas[0].Error.Message.Should().Contain(descricao);
    }

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    public void EtapasAtendidas_ConformeBancasENota_LigaSomenteQuandoResolvida(bool naEtapa, bool naFase, bool enem, bool ligada)
    {
        CronogramaDoProcesso cronograma = Cronograma(naFase);
        EtapasDoProcesso etapas = Etapa(naEtapa, enem);
        IReadOnlyList<(ChaveLocal Banca, Guid BancaId, Guid Etapa)> atendidas = BancaDaConsultaDoInep.EtapasAtendidas(cronograma, etapas);
        Guid id = naEtapa ? etapas.Etapas[0].Bancas.Declaradas[0].Id : naFase ? cronograma.Fases[0].Bancas.Declaradas[0].Id : Guid.Empty;
        if (ligada) atendidas.Should().Equal((ChaveLocal.Criar("avaliacao").Value, id, etapas.Etapas[0].Id));
        else atendidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false, true, true, true)]
    [InlineData(false, true, true, true, true)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, true, true, true, false)]
    public void Conferir_AtoNaEtapa_RecusaSomenteBancaQueAtende(bool naEtapa, bool naFase, bool enem, bool comAto, bool recusa)
    {
        BancaRetirada banca = Retirada("avaliacao");
        EtapasDoProcesso etapas = Etapa(naEtapa, enem);
        CronogramaDoProcesso cronograma = Cronograma(naFase);
        if (naEtapa) banca = banca with { Id = etapas.Etapas[0].Bancas.Declaradas[0].Id };
        else if (naFase) banca = banca with { Id = cronograma.Fases[0].Bancas.Declaradas[0].Id };
        AtosDasBancas atos = AtosDasBancas.Nenhum with { EtapasComEnvioOuNotaDoInep = comAto ? new HashSet<Guid> { etapas.Etapas[0].Id } : new HashSet<Guid>() };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, false, false) with { AtosDasBancas = atos }, cronograma, etapas);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal(recusa ? [(RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, banca.Ponteiro)] : []);
        if (recusa) recusas[0].Error.Message.Should().Contain(etapas.Etapas[0].Nome);
    }

    [Fact]
    public void Conferir_MesmaChaveEmEtapasDiferentes_RecusaSomenteBancaComAto()
    {
        BancaDaEtapa primeira = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_a").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());
        BancaDaEtapa segunda = BancaDaEtapa.Criar(primeira.Chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("NOTA") with { NotaDoEnem = true, Bancas = [primeira] }, EtapaNaFase("NOTA", "Outra etapa") with { NotaDoEnem = true, Bancas = [segunda] });
        BancaRetirada retirada1 = Retirada("banca_a") with { Id = primeira.Id };
        BancaRetirada retirada2 = Retirada("banca_a") with { Id = segunda.Id, Ponteiro = "/etapas/1/bancas" };
        AtosDasBancas atos = AtosDasBancas.Nenhum with { EtapasComEnvioOuNotaDoInep = new HashSet<Guid> { etapas.Etapas[0].Id } };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([retirada1, retirada2], Dados(retirada1.Id, false, false) with { AtosDasBancas = atos }, Cronograma(false), etapas);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal((RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, retirada1.Ponteiro));
    }

    [Fact]
    public void Conferir_AtoEmEtapaDeOutraBanca_NaoRecusa()
    {
        BancaRetirada banca = Retirada("avaliacao");
        BancaDaEtapa primeira = BancaDaEtapa.Criar(banca.Banca, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());
        banca = banca with { Id = primeira.Id };
        BancaDaEtapa outra = BancaDaEtapa.Criar(ChaveLocal.Criar("outra").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra());
        EtapasDoProcesso etapas = Etapas(EtapaNaFase("NOTA") with { NotaDoEnem = true, Bancas = [primeira] },
            EtapaNaFase("NOTA", "Outra etapa") with { NotaDoEnem = true, Bancas = [outra] });
        AtosDasBancas atos = AtosDasBancas.Nenhum with { EtapasComEnvioOuNotaDoInep = new HashSet<Guid> { etapas.Etapas[1].Id } };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, false, false) with { AtosDasBancas = atos }, Cronograma(false), etapas);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_TodosOsTiposDeAto_ListaNaOrdem()
    {
        BancaRetirada banca = Retirada("avaliacao");
        EtapasDoProcesso etapas = Etapa(true, true);
        banca = banca with { Id = etapas.Etapas[0].Bancas.Declaradas[0].Id };
        HashSet<Guid> ids = [banca.Id];
        AtosDasBancas atos = new(ids, ids, ids, ids, ids, new HashSet<Guid> { etapas.Etapas[0].Id }, ids);
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, false, false) with { AtosDasBancas = atos }, Cronograma(false), etapas);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal((RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, banca.Ponteiro));
        recusas[0].Error.Message.Should().Be($"A {banca.Citacao} não pode ser retirada, pois já praticou ato: decisão da homologação das inscrições, parecer da classificação, apontamento de erro na classificação, publicação, envio ao INEP gerado, recebimento de recurso para julgar, envio ao INEP ou nota importada na etapa '{etapas.Etapas[0].Nome}'.");
    }

    private static CronogramaDoProcesso Cronograma(bool banca) => Fases(new ModeloDeFase("NOTA", 1)
    {
        Bancas = banca ? [BancaRequerida.Criar(ChaveLocal.Criar("avaliacao").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), [], BancasDeTeste.Regra())] : [],
    });

    private static EtapasDoProcesso Etapa(bool banca, bool enem) => Etapas(EtapaNaFase("NOTA") with
    {
        NotaDoEnem = enem,
        Bancas = banca ? [BancaDaEtapa.Criar(ChaveLocal.Criar("avaliacao").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), BancasDeTeste.Regra())] : [],
    });
    [Theory]
    [InlineData(true, false, "designação registrada")]
    [InlineData(false, true, "designação em montagem")]
    public void Conferir_BancaComDesignacao_RecusaComTipoDeDesignacao(bool registrada, bool montagem, string tipo)
    {
        BancaRetirada banca = Retirada("avaliacao");
        FieldError recusa = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, registrada, montagem))
            .Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/cronograma/fases/0/bancasRequeridas");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
        recusa.Error.Message.Should().Contain("avaliacao").And.Contain(tipo);
        recusa.Error.Message.Should().NotContain("pessoa").And.NotContain("conta");
    }

    [Fact]
    public void Conferir_DesignacaoRevogadaIsolada_NaoRecusa() =>
        ConferenciaDosVinculosDasBancasRetiradas.Conferir([Retirada("avaliacao")], Dados(Guid.NewGuid(), false, false)).Should().BeEmpty();

    [Fact]
    public void Conferir_DuasDesignacoesEmDuasBancas_RecusaUmaVezPorBanca()
    {
        BancaRetirada primeira = Retirada("primeira");
        BancaRetirada segunda = Retirada("segunda");
        DadosDaExecucao dados = Dados(primeira.Id, true, true) with
        {
            BancasComDesignacaoRegistrada = new HashSet<Guid> { primeira.Id, segunda.Id },
            BancasComDesignacaoEmMontagem = new HashSet<Guid> { primeira.Id, segunda.Id },
        };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([primeira, segunda], dados);
        recusas.Should().HaveCount(2);
        recusas[0].Error.Message.Should().Contain("primeira").And.Contain("designação registrada").And.Contain("designação em montagem");
        recusas[1].Error.Message.Should().Contain("segunda").And.Contain("designação registrada").And.Contain("designação em montagem");
        recusas.Should().OnlyContain(recusa => recusa.Field == primeira.Ponteiro);
    }

    [Fact]
    public void Conferir_SemRetirada_NaoRecusa() =>
        ConferenciaDosVinculosDasBancasRetiradas.Conferir([], Dados(Guid.NewGuid(), true, true)).Should().BeEmpty();

    [Fact]
    public void Conferir_BancaComAto_RecusaNoPonteiroDaBanca()
    {
        BancaRetirada banca = Retirada("avaliacao");
        DadosDaExecucao dados = Dados(banca.Id, false, false) with { AtosDasBancas = Atos(banca.Id) };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], dados);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal((RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, banca.Ponteiro));
        recusas[0].Error.Message.Should().Be($"A {banca.Citacao} não pode ser retirada, pois já praticou ato: publicação.");
    }

    [Fact]
    public void Conferir_BancaSemAtoEDesignacao_NaoRecusa()
    {
        BancaRetirada banca = Retirada("avaliacao");
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], Dados(banca.Id, false, false));
        recusas.Select(r => (r.Error.Code, r.Field)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_BancaComDesignacaoEAto_RecusaAmbosNaOrdem()
    {
        BancaRetirada banca = Retirada("avaliacao");
        DadosDaExecucao dados = Dados(banca.Id, true, false) with { AtosDasBancas = Atos(banca.Id) };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], dados);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal(
            (RetificacaoErrorCodes.BancaComDesignacaoNaoSai, banca.Ponteiro), (RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, banca.Ponteiro));
    }

    [Fact(DisplayName = "A banca que recebeu recurso não sai, e a outra banca da mesma retificação também é conferida: as recusas saem todas, na ordem")]
    public void Conferir_RecursoEncaminhadoComOutrasRecusas_ListaTodasNaOrdem()
    {
        (BancaRetirada primeira, BancaRetirada segunda) = (Retirada("primeira"), Retirada("segunda") with { Ponteiro = "/cronograma/fases/1/bancasRequeridas" });
        DadosDaExecucao dados = Dados(segunda.Id, false, true) with
        {
            AtosDasBancas = AtosDasBancas.Nenhum with { ComRecursoEncaminhado = new HashSet<Guid> { primeira.Id, segunda.Id } },
        };

        ConferenciaDosVinculosDasBancasRetiradas.Conferir([primeira, segunda], dados).Select(static recusa => (recusa.Error.Code, recusa.Field)).Should().Equal(
            (RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, primeira.Ponteiro),
            (RetificacaoErrorCodes.BancaComDesignacaoNaoSai, segunda.Ponteiro),
            (RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, segunda.Ponteiro));
    }

    [Fact]
    public void Conferir_BancaComAtoNaoRetirada_NaoRecusa()
    {
        BancaRetirada banca = Retirada("avaliacao");
        DadosDaExecucao dados = Dados(banca.Id, false, false) with { AtosDasBancas = Atos(banca.Id) };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([Retirada("outra")], dados);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_SegundaBancaComAto_RecusaNoPonteiroDaSegunda()
    {
        BancaRetirada primeira = Retirada("primeira");
        BancaRetirada segunda = Retirada("segunda") with { Ponteiro = "/cronograma/fases/1/bancasRequeridas" };
        DadosDaExecucao dados = Dados(segunda.Id, false, false) with { AtosDasBancas = Atos(segunda.Id) };
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDasBancasRetiradas.Conferir([primeira, segunda], dados);
        recusas.Select(r => (r.Error.Code, r.Field)).Should().Equal((RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, segunda.Ponteiro));
    }

    [Fact]
    public void Conferir_AnaliseComPessoasNaPortaria_RecusaComONumeroDaPortaria()
    {
        BancaRetirada banca = Retirada("avaliacao");
        DadosDaExecucao dados = Dados(banca.Id, false, false) with
        {
            PortariasComPessoasPorBanca = new Dictionary<Guid, IReadOnlyList<string>> { [banca.Id] = ["12/2026"] },
        };

        FieldError recusa = ConferenciaDosVinculosDasBancasRetiradas.Conferir([banca], dados).Should().ContainSingle().Subject;

        recusa.Field.Should().Be(banca.Ponteiro);
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.BancaComPessoasNaPortariaNaoSai);
        recusa.Error.Message.Should().Contain("portaria nº 12/2026");
    }

    private static AtosDasBancas Atos(Guid id) => AtosDasBancas.Nenhum with { ComPublicacao = new HashSet<Guid> { id } };

    private static BancaRetirada Retirada(string chave) =>
        new(LugarDaBanca.Fase, "prova", ChaveLocal.Criar(chave).Value, Guid.NewGuid(), "/cronograma/fases/0/bancasRequeridas");

    private static DadosDaExecucao Dados(Guid banca, bool registrada, bool montagem) => new()
    {
        Instante = FaseDaRetificacaoDeTeste.Instante,
        FasesIniciadas = FasesIniciadas.Nenhuma,
        ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>(),
        BancasComDesignacaoRegistrada = registrada ? new HashSet<Guid> { banca } : new HashSet<Guid>(),
        BancasComDesignacaoEmMontagem = montagem ? new HashSet<Guid> { banca } : new HashSet<Guid>(),
    };
}

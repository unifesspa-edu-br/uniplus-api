namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProjecaoDasIdentidadesDasBancasTests
{
    [Fact]
    public void ProjetarEtapa_DeclaracaoDivergente_UsaIdentidade()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        EtapaProcesso etapa = CriarEtapa();
        etapa.DefinirBancas([banca]);
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        identidade.ConciliarDeclaracao(new(identidade.Chave, [Modalidade()], [Item()]));

        BancaDaEtapaDto resultado = ProjecaoDaEtapaDoProcesso.ProjetarEtapa(etapa, new([identidade])).Bancas.Single();

        resultado.ItensDeConferencia!.Single().Chave.Should().Be("identidade");
        resultado.ModalidadesDaConvocacao.Should().Equal("AC");
    }

    [Fact]
    public void ProjetarEtapa_IdentidadeSemFiltro_OmiteModalidades()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        EtapaProcesso etapa = CriarEtapa();
        etapa.DefinirBancas([banca]);
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));

        BancaDaEtapaDto resultado = ProjecaoDaEtapaDoProcesso.ProjetarEtapa(etapa, new([identidade])).Bancas.Single();

        resultado.ModalidadesDaConvocacao.Should().BeNull();
    }

    [Fact]
    public void ProjetarFase_DeclaracaoDivergente_UsaIdentidade()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.NewGuid()), []);
        FaseCronograma fase = CriarFase(banca);
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        identidade.ConciliarDeclaracao(new(identidade.Chave, [], [Item()]));

        BancaRequeridaDto resultado = ProjecaoDaFaseDoCronograma.ProjetarFase(fase, QuantidadesDeTeste.Nenhuma, new([identidade])).BancasRequeridas.Single();

        resultado.ItensDeConferencia!.Single().Chave.Should().Be("identidade");
        resultado.ModalidadesDaConvocacao.Should().NotBeNull().And.BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjetarBancas_ImpedimentoDeclarado_DevolveOValor(bool impedimento)
    {
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(ChaveLocal.Criar("etapa_banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        BancaRequerida bancaDaFase = BancaRequerida.Criar(ChaveLocal.Criar("fase_banca").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.NewGuid()), []);
        bancaDaEtapa.DeclararImpedimentoDeQuemAvaliou(impedimento);
        bancaDaFase.DeclararImpedimentoDeQuemAvaliou(impedimento);
        EtapaProcesso etapa = CriarEtapa();
        etapa.DefinirBancas([bancaDaEtapa]);

        ProjecaoDaEtapaDoProcesso.ProjetarEtapa(etapa, new([IdentidadesDasBancasDeTeste.Da(bancaDaEtapa)])).Bancas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
        ProjecaoDaFaseDoCronograma.ProjetarFase(CriarFase(bancaDaFase), QuantidadesDeTeste.Nenhuma, new([IdentidadesDasBancasDeTeste.Da(bancaDaFase)])).BancasRequeridas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
    }

    [Fact(DisplayName = "A consulta devolve o critério de atribuição do recurso com o código e o rótulo, na fase e na etapa")]
    public void ProjetarBancas_CriterioDeclarado_DevolveCodigoERotulo()
    {
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(ChaveLocal.Criar("etapa_banca").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.NewGuid()));
        BancaRequerida bancaDaFase = BancaRequerida.Criar(ChaveLocal.Criar("fase_banca").Value, TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.NewGuid()), []);
        bancaDaEtapa.DeclararDistribuicaoDosCadastros(null, null, "PREFERIR_QUEM_AVALIOU", "banca");
        bancaDaFase.DeclararDistribuicaoDosCadastros(null, null, "PREFERIR_QUEM_AVALIOU", "banca");
        EtapaProcesso etapa = CriarEtapa();
        etapa.DefinirBancas([bancaDaEtapa]);
        CodigoComRotulo<CriterioDeAtribuicaoDoRecurso> esperado = CodigoComRotulo<CriterioDeAtribuicaoDoRecurso>.De(CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou);

        ProjecaoDaEtapaDoProcesso.ProjetarEtapa(etapa, new([IdentidadesDasBancasDeTeste.Da(bancaDaEtapa)])).Bancas.Single().CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
        ProjecaoDaFaseDoCronograma.ProjetarFase(CriarFase(bancaDaFase), QuantidadesDeTeste.Nenhuma, new([IdentidadesDasBancasDeTeste.Da(bancaDaFase)])).BancasRequeridas.Single().CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
    }

    private static ItemDeConferencia Item() => ItemDeConferencia.Criar(ChaveLocal.Criar("identidade").Value, "Texto da identidade", 1);

    private static ModalidadeDaConvocacaoCopiada Modalidade() => ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid());

    private static EtapaProcesso CriarEtapa()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.NewGuid(), "PROVA", "Prova",
            admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        return EtapaProcesso.Reidratar(ChaveLocal.Criar("etapa").Value, Guid.NewGuid(),
            new IdentificacaoDaEtapa("Prova", CaraterEtapa.Ambas, tipo, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null), null);
    }

    private static FaseCronograma CriarFase(BancaRequerida banca) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value, Guid.NewGuid(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "AVALIACAO", OrigemDataFase.NoEdital, true, false, false, false),
        new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [banca]);
}

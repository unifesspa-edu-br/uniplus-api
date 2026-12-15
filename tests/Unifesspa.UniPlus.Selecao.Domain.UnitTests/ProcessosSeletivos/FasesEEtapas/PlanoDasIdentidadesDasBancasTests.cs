namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PlanoDasIdentidadesDasBancasTests
{
    private static ChaveLocal Chave(string valor = "banca") => ChaveLocal.Criar(valor).Value;

    private static BancaRequerida NovaBancaDaFase(string chave = "banca") => BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, Chave(chave));

    private static BancaDaEtapa NovaBancaDaEtapa(string chave = "banca") => BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, Chave(chave));

    private static FaseCronograma Fase(params BancaRequerida[] bancas) => new ModeloDeFase("INSCRICAO", 1) { Bancas = bancas }.Criar();

    private static EtapaProcesso Etapa(params BancaDaEtapa[] bancas) => new ModeloDeEtapa("Prova") { Bancas = bancas }.Criar();

    [Fact]
    public void Planejar_SemBancas_DevolveTrocaVazia()
    {
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([], [], [], new([]));
        troca.Saem.Should().BeEmpty();
        troca.Entram.Should().BeEmpty();
    }

    [Fact]
    public void Planejar_BancasDaFaseEDaEtapa_CopiaIdentidades()
    {
        BancaRequerida fase = NovaBancaDaFase("fase_banca");
        BancaDaEtapa etapa = NovaBancaDaEtapa("etapa_banca");
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([], [Fase(fase)], [Etapa(etapa)], new([]));
        troca.Saem.Should().BeEmpty();
        troca.Entram.Select(static identidade => (identidade.Id, identidade.Chave, identidade.Lugar))
            .Should().Equal((fase.Id, fase.Chave, LugarDaBanca.Fase), (etapa.Id, etapa.Chave, LugarDaBanca.Etapa));
    }

    [Fact]
    public void Planejar_MesmoEstado_DevolveTrocaVazia()
    {
        FaseCronograma fase = Fase(NovaBancaDaFase());
        EtapaProcesso etapa = Etapa(NovaBancaDaEtapa());
        Troca<IdentidadeDaBanca> primeira = PlanoDasIdentidadesDasBancas.Planejar([], [fase], [etapa], new([]));
        Troca<IdentidadeDaBanca> segunda = PlanoDasIdentidadesDasBancas.Planejar(primeira.Entram, [fase], [etapa], new([]));
        segunda.Saem.Should().BeEmpty();
        segunda.Entram.Should().BeEmpty();
    }

    [Fact]
    public void Planejar_BancaRetiradaDaFase_RetiraIdentidade()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(NovaBancaDaFase());
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([identidade], [Fase()], [], new([]));
        troca.Saem.Should().ContainSingle().Which.Should().BeSameAs(identidade);
        troca.Entram.Should().BeEmpty();
    }

    [Fact]
    public void Planejar_EtapaRetirada_RetiraIdentidadeDaBanca()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(NovaBancaDaEtapa());
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([identidade], [], [], new([]));
        troca.Saem.Should().ContainSingle().Which.Should().BeSameAs(identidade);
        troca.Entram.Should().BeEmpty();
    }

    [Fact]
    public void Planejar_TipoEPosicaoAlterados_MantemIdentidade()
    {
        BancaDaEtapa original = NovaBancaDaEtapa();
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(original);
        BancaDaEtapa alterada = BancaDaEtapa.ReconstruirDosDadosSalvos(original.Chave, original.Id,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        BancaDaEtapa outra = BancaDaEtapa.Criar(Chave("outra"),
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        EtapaProcesso etapa = Etapa(outra, alterada);
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([identidade], [], [etapa], new([]));
        alterada.PosicaoNoTipo.Should().Be(2);
        troca.Saem.Should().BeEmpty();
        troca.Entram.Should().ContainSingle().Which.Id.Should().Be(outra.Id);
    }

    [Fact]
    public void Planejar_NovaBancaComMesmaChave_TrocaIdentidade()
    {
        IdentidadeDaBanca antiga = IdentidadesDasBancasDeTeste.Da(NovaBancaDaFase());
        BancaRequerida nova = NovaBancaDaFase();
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([antiga], [Fase(nova)], [], new([]));
        troca.Saem.Should().ContainSingle().Which.Should().BeSameAs(antiga);
        troca.Entram.Should().ContainSingle().Which.Id.Should().Be(nova.Id);
        nova.Chave.Should().Be(antiga.Chave);
    }

    [Fact]
    public void Planejar_VariasFasesEEtapas_EntramNaOrdemRecebida()
    {
        BancaRequerida primeira = NovaBancaDaFase("primeira");
        BancaRequerida segunda = NovaBancaDaFase("segunda");
        BancaDaEtapa terceira = NovaBancaDaEtapa("terceira");
        BancaDaEtapa quarta = NovaBancaDaEtapa("quarta");
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([], [Fase(primeira), Fase(segunda)], [Etapa(terceira), Etapa(quarta)], new([]));
        troca.Entram.Select(static identidade => identidade.Id).Should().Equal(primeira.Id, segunda.Id, terceira.Id, quarta.Id);
    }
}

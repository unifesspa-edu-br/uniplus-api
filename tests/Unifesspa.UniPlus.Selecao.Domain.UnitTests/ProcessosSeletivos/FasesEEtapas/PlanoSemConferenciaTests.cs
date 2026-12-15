namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PlanoSemConferenciaTests
{
    private static BancaRequerida Banca() => BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("banca").Value);

    private static FaseCronograma Fase(BancaRequerida banca) => new ModeloDeFase("INSCRICAO", 1) { Bancas = [banca] }.Criar();

    [Fact]
    public void Planejar_BancaNovaSemConferencia_CriaIdentidadeVazia()
    {
        BancaRequerida banca = Banca();
        IdentidadeDaBanca identidade = PlanoDasIdentidadesDasBancas.Planejar([], [Fase(banca)], [], new([])).Entram.Single();
        identidade.ItensDeConferencia.Should().BeEmpty();
        identidade.ModalidadesDaConvocacao.Should().BeEmpty();
        identidade.FiltroDeModalidadesDeclarado.Should().BeFalse();
    }

    [Fact]
    public void Planejar_BancaMantidaSemConferencia_PreservaListasEFiltro()
    {
        BancaRequerida banca = Banca();
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        identidade.ConciliarDeclaracao(new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())], [ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Texto", 1)]));
        ItemDeConferencia item = identidade.ItensDeConferencia.Single();
        ModalidadeDaConvocacaoCopiada modalidade = identidade.ModalidadesDaConvocacao.Single();
        PlanoDasIdentidadesDasBancas.Planejar([identidade], [Fase(banca)], [], new([]));
        identidade.ItensDeConferencia.Should().ContainSingle().Which.Should().BeSameAs(item);
        identidade.ModalidadesDaConvocacao.Should().ContainSingle().Which.Should().BeSameAs(modalidade);
        identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.ProcessoComRecursoDeTeste;

public sealed class FaseReidratadaBuilderTests
{
    private static readonly DateTimeOffset Inicio = new(2027, 3, 10, 0, 0, 0, TimeSpan.Zero);

    private static string[] CausasDaFaseTrocada(ProcessoSeletivo processo, FaseCronograma nova) => Codigos(
        processo, ConfiguracaoLidaBuilder.Do(processo).TrocandoFase(nova.Codigo, nova).Montar(), CadastrosDeTeste.Para(processo));

    [Fact(DisplayName = "A cópia sem diferença guarda a identidade, o período, os produtos e as bancas da fase")]
    public void Montar_SemDiferenca_GuardaOQueAFaseTem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma fase = processo.CronogramaFases.Single();

        FaseCronograma copia = FaseReidratadaBuilder.De(fase).Montar();

        copia.Should().NotBeSameAs(fase);
        (copia.Id, copia.Codigo, copia.Ordem, copia.Inicio, copia.Fim).Should().Be((fase.Id, fase.Codigo, fase.Ordem, fase.Inicio, fase.Fim));
        copia.Produtos.Should().HaveCount(fase.Produtos.Count);
        copia.BancasRequeridas.Should().HaveCount(fase.BancasRequeridas.Count);
        copia.TiposDeDecisao.Should().Equal(fase.TiposDeDecisao);
        CausasDaFaseTrocada(processo, copia).Should().BeEmpty();
    }

    [Fact(DisplayName = "O período com o fim antes do início é recusado só pela conferência")]
    public void ComPeriodo_FimAntesDoInicio_ConferenciaRecusaOPeriodo()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        FaseCronograma copia = FaseReidratadaBuilder.De(processo.CronogramaFases.Single()).ComPeriodo(Inicio, Inicio.AddDays(-5)).Montar();

        (copia.Inicio, copia.Fim).Should().Be((Inicio, Inicio.AddDays(-5)));
        CausasDaFaseTrocada(processo, copia).Should().Equal("FaseCronograma.JanelaInvertida");
    }

    [Fact(DisplayName = "A fase com recurso e sem produtos fica sem o preliminar em que o prazo ancora")]
    public void SemProdutos_FaseComRecurso_ConferenciaRecusaAAncora()
    {
        ProcessoSeletivo processo = Criar();
        string[] semDefeito = CausasDaFaseTrocada(processo, FaseReidratadaBuilder.De(processo.CronogramaFases.Single()).Montar());

        FaseCronograma copia = FaseReidratadaBuilder.De(processo.CronogramaFases.Single()).SemProdutos().Montar();

        copia.Produtos.Should().BeEmpty();
        copia.RegraRecurso.Should().NotBeNull();
        Acrescentados(semDefeito, CausasDaFaseTrocada(processo, copia)).Should().Contain("RegraRecursoFase.FaseSemProdutoPreliminar");
    }

    [Fact(DisplayName = "A fase sem recurso e sem produtos guarda a identidade e deixa o resultado sem quem o produza")]
    public void SemProdutos_FaseSemRecurso_GuardaAIdentidade()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma fase = processo.CronogramaFases.Single();

        FaseCronograma copia = FaseReidratadaBuilder.De(fase).SemRegraDeRecurso().SemProdutos().Montar();

        copia.Id.Should().Be(fase.Id);
        copia.Produtos.Should().BeEmpty();
        CausasDaFaseTrocada(processo, copia).Should().Contain("ProcessoSeletivo.VagasSemFaseQueProduzResultado");
    }

    [Fact(DisplayName = "Os tipos de decisão informados substituem os da fase, e sem nenhum o motivo escolhido fica sem tipo declarado")]
    public void ComTiposDeDecisao_SubstituemOsDaFase()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma fase = processo.CronogramaFases.Single();

        FaseCronograma sem = FaseReidratadaBuilder.De(fase).ComTiposDeDecisao().Montar();
        FaseCronograma outro = FaseReidratadaBuilder.De(fase).ComTiposDeDecisao(TipoMotivoDeDecisao.Classificacao).Montar();

        sem.TiposDeDecisao.Should().BeEmpty();
        outro.TiposDeDecisao.Should().Equal(TipoMotivoDeDecisao.Classificacao);
        CausasDaFaseTrocada(processo, sem).Should().Contain("MotivoDeDecisao.TipoDeDecisaoNaoDeclarado");
    }

    [Fact(DisplayName = "Sem as bancas exigidas, a conferência recusa a homologação sem banca e a fase original não muda")]
    public void SemBancasExigidas_ConferenciaRecusaAHomologacaoSemBanca()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma fase = processo.CronogramaFases.Single();
        int bancas = fase.BancasRequeridas.Count;

        FaseCronograma copia = FaseReidratadaBuilder.De(fase).ComBancas(BancasDeTeste.DeRecursosDaFase()).Montar();

        copia.BancasRequeridas.Should().ContainSingle();
        fase.BancasRequeridas.Should().HaveCount(bancas);
        CausasDaFaseTrocada(processo, copia).Should().Equal("ProcessoSeletivo.HomologacaoDasInscricoesSemBanca");
    }
}

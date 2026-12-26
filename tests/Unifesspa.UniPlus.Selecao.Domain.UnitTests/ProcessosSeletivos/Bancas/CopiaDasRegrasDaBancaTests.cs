namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A banca que a unidade cadastra segue, em memória, todas as regras publicadas da origem.</summary>
public sealed class CopiaDasRegrasDaBancaTests
{
    private const string Ppi = "LB_PPI";

    [Fact]
    public void DaEtapa_ComDeclaracoesDeRecurso_CopiaAsDeclaracoes()
    {
        BancaDaEtapa origem = BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);
        origem.DeclararDistribuicaoDosCadastros(DistribuicaoDosCadastrosDaBanca.Criar(null, null, "banca", "QUEM_AVALIOU").Value!);
        origem.DeclararRedesignacao(true, false);
        origem.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        BancaDaEtapa copia = origem.ComAsMesmasRegras(Guid.CreateVersion7());
        copia.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(CriterioDeAtribuicaoDoRecurso.QuemAvaliou);
        copia.PresidenciaPodeRedesignarAnalise.Should().BeTrue();
        copia.PresidenciaPodeRedesignarRecurso.Should().BeFalse();
        copia.BancaQueJulgaORecurso.Should().Be(BancaQueJulgaORecurso.OutraBancaDaAnalise);
    }

    [Fact]
    public void DaFase_ComDeclaracoesDeRecurso_CopiaAsDeclaracoes()
    {
        BancaRequerida origem = BancasDeTeste.DeRecursosDaFase();
        origem.DeclararDistribuicaoDosCadastros(DistribuicaoDosCadastrosDaBanca.Criar(null, null, "banca", "QUEM_AVALIOU").Value!);
        origem.DeclararRedesignacao(false, true);
        origem.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
        BancaRequerida copia = origem.ComAsMesmasRegras(Guid.CreateVersion7());
        copia.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(CriterioDeAtribuicaoDoRecurso.QuemAvaliou);
        copia.PresidenciaPodeRedesignarAnalise.Should().BeFalse();
        copia.PresidenciaPodeRedesignarRecurso.Should().BeTrue();
        copia.BancaQueJulgaORecurso.Should().Be(BancaQueJulgaORecurso.OutraBancaDaAnalise);
    }

    [Fact(DisplayName = "A cópia da banca da etapa só difere da origem no identificador")]
    public void DaEtapa_SoOIdentificadorMuda()
    {
        Guid id = Guid.CreateVersion7();
        BancaDaEtapa origem = BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);
        origem.DeclararImpedimentoDeQuemAvaliou(true);

        BancaDaEtapa copia = origem.ComAsMesmasRegras(id);

        copia.Id.Should().Be(id);
        copia.Should().BeEquivalentTo(origem, static opcoes => opcoes.Excluding(static banca => banca.Id).Excluding(static banca => banca.CreatedAt));
    }

    [Fact(DisplayName = "A cópia da banca da fase leva as categorias que ela julga, sem as tirar da origem")]
    public void DaFase_LevaAsCategorias()
    {
        Guid id = Guid.CreateVersion7();
        CategoriaJulgada categoria = CategoriaJulgada.Criar(Guid.CreateVersion7(), "RENDA", "Renda");
        BancaRequerida origem = BancaRequerida.Criar(ChaveLocal.Criar("renda").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental),
            [categoria], BancasDeTeste.Regra(), consequenciaDaAusencia: ConsequenciaDoDescumprimento.EliminaDoProcesso);

        BancaRequerida copia = origem.ComAsMesmasRegras(id);

        (copia.Id, copia.Chave, copia.Tipo, copia.RegraDeDeliberacao, copia.ConsequenciaDaAusencia)
            .Should().Be((id, origem.Chave, origem.Tipo, origem.RegraDeDeliberacao, ConsequenciaDoDescumprimento.EliminaDoProcesso));
        copia.CandidatosAtendidos.Should().ContainSingle().Which.Should().NotBeSameAs(categoria)
            .And.BeEquivalentTo(new { categoria.CategoriaDocumentoOrigemId, categoria.Codigo, categoria.Nome });
        origem.CandidatosAtendidos.Should().Equal(categoria);
    }

    [Theory(DisplayName = "A cadastrada fica na análise da origem, depois das do edital, com ou sem modalidades declaradas")]
    [InlineData(true)]
    [InlineData(false)]
    public void Analise_ReuneACadastradaComAOrigem(bool declaraModalidades)
    {
        ConfiguracaoPublicada configuracao = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("a", TipoDeBanca.Entrevista, declaraModalidades ? [Ppi] : null)
            .ComBancaNaFase("b", TipoDeBanca.Entrevista, declaraModalidades ? [Ppi] : null).Configuracao();
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single();
        BancaRequerida[] doEdital = [.. fase.BancasRequeridas];
        BancaRequerida cadastrada = doEdital[0].ComAsMesmasRegras(Guid.CreateVersion7());
        fase.IncluirBancas([cadastrada]);

        IEnumerable<Guid[]> analises = AnaliseComBancas.Da(fase, configuracao).Select(static analise => analise.Bancas.Select(static banca => banca.Id).ToArray());

        Guid[][] esperadas = declaraModalidades
            ? [[doEdital[0].Id, doEdital[1].Id, cadastrada.Id]]
            : [[doEdital[0].Id, cadastrada.Id], [doEdital[1].Id]];
        analises.Should().BeEquivalentTo(esperadas, static opcoes => opcoes.WithStrictOrdering());
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class RegraDeAplicabilidadeEntreOfertasTests
{
    [Fact]
    public void Publicacao_RegrasDiferentes_AcumulaComOutraRecusaEmOrdem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ComOfertas(processo, divergente: true);

        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo))
            .Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
                ("distribuicaoVagas[1].modalidadeIds[0]", ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado),
                ("distribuicaoVagas[1].modalidadeIds[0]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente));
    }

    [Fact]
    public void Publicacao_RegrasIguais_NaoAcrescentaRecusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ComOfertas(processo, divergente: false);

        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Painel_RegrasEntreOfertas_IndicaSeSaoIguais(bool divergente)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = ComOfertas(processo, divergente);

        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(processo))
            .Single(static item => item.Codigo == "modalidade_regra_de_aplicabilidade_divergente").Ok.Should().Be(!divergente);
    }

    private static ConfiguracaoDeclarada ComOfertas(ProcessoSeletivo processo, bool divergente)
    {
        ConfiguracaoDeclarada original = processo.Declaracao();
        ModalidadeSelecionada primeira = Ampla();
        ModalidadeSelecionada segunda = divergente
            ? Modalidade("AC", Domain.Enums.NaturezaLegalModalidade.Ampla, ExigeTodos("PCD")) : Ampla();
        VagasDeclaradas vagas = new([Oferta([primeira], OfertaCursoDeTeste.Medicina), Oferta([segunda], OfertaCursoDeTeste.Pedagogia)],
            original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada, original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado, null);
        return new ConfiguracaoDeclarada(original.Identidade, original.Cronograma, original.Avaliacao, vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }
}

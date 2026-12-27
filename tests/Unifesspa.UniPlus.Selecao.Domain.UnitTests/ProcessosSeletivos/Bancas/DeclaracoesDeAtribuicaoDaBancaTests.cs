namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class DeclaracoesDeAtribuicaoDaBancaTests
{
    [Theory]
    [InlineData("QUEM_AVALIOU", CriterioDeAtribuicaoDoRecurso.QuemAvaliou)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador)]
    [InlineData("SEM_PREFERENCIA", CriterioDeAtribuicaoDoRecurso.SemPreferencia)]
    [InlineData(null, null)]
    public void Criar_CriterioConhecidoOuAusente_ConservaDeclaracao(string? codigo, CriterioDeAtribuicaoDoRecurso? esperado)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, null, "banca", codigo);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);
    }

    [Theory]
    [InlineData("PREFERIR_QUEM_AVALIOU")]
    [InlineData("EXIGIR_MESMA_COMPOSICAO")]
    [InlineData("")]
    public void Criar_CriterioDesconhecido_AcumulaRecusas(string codigo)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(0, "DESCONHECIDA", "banca", codigo);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            BancaErrorCodes.LimiteDeCadastrosInvalido, BancaErrorCodes.FormaDeAtribuicaoInvalida,
            BancaErrorCodes.CriterioDeAtribuicaoDoRecursoInvalido);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void DeclararRedesignacao_NasBancas_ConservaCadaValor(bool? analise, bool? recurso)
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaRequerida fase = BancaRequerida.Criar(chave, tipo, []);
        BancaDaEtapa etapa = BancaDaEtapa.Criar(chave, tipo);
        fase.DeclararRedesignacao(analise, recurso);
        etapa.DeclararRedesignacao(analise, recurso);
        (fase.PresidenciaPodeRedesignarAnalise, fase.PresidenciaPodeRedesignarRecurso).Should().Be((analise, recurso));
        (etapa.PresidenciaPodeRedesignarAnalise, etapa.PresidenciaPodeRedesignarRecurso).Should().Be((analise, recurso));
    }

    [Fact]
    public void DeclararDistribuicao_NasBancas_ConservaCriterio()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaRequerida fase = BancaRequerida.Criar(chave, tipo, []);
        BancaDaEtapa etapa = BancaDaEtapa.Criar(chave, tipo);
        fase.DeclararDistribuicaoDosCadastros(null, null, "banca", "QUEM_AVALIOU").IsSuccess.Should().BeTrue();
        etapa.DeclararDistribuicaoDosCadastros(null, null, "banca", "SEM_PREFERENCIA").IsSuccess.Should().BeTrue();
        fase.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(CriterioDeAtribuicaoDoRecurso.QuemAvaliou);
        etapa.Distribuicao.CriterioDeAtribuicaoDoRecurso.Should().Be(CriterioDeAtribuicaoDoRecurso.SemPreferencia);
    }
}

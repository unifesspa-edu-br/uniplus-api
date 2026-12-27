namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class AssuncaoPorSubstituicaoTests
{
    private readonly JulgamentoDeTeste _teste = new(JulgamentoDeTeste.UmaSoPessoaDecide);

    [Theory]
    [InlineData("MANUAL")]
    [InlineData("AUTOMATICA")]
    [InlineData(null)]
    public void Assumir_QuemSubstituiAResponsavel_AdmiteSemJustificativa(string? forma)
    {
        AtribuicaoDoJulgamento anterior = _teste.Assumir(_teste.Integrante).Value!;
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);

        Result<AtribuicaoDoJulgamento> resultado = _teste.Assumir(_teste.Suplente, JulgamentoDeTeste.Distribuicao(forma));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.AtribuicaoAnteriorId.Should().Be(anterior.Id);
        resultado.Value.AssumidaPorSubstituicao.Should().BeTrue();
        resultado.Value.Justificativa.Should().BeNull();
        anterior.AssumidaPorSubstituicao.Should().BeFalse();
    }

    [Fact]
    public void Assumir_TitularRetornaERecursoEstaComSuplente_AdmiteATitular()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        AtribuicaoDoJulgamento anterior = _teste.Assumir(_teste.Suplente).Value!;

        Result<AtribuicaoDoJulgamento> resultado = _teste.Julgamento.Assumir(_teste.Atuacao(_teste.Integrante, 4));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.AtribuicaoAnteriorId.Should().Be(anterior.Id);
        resultado.Value.AssumidaPorSubstituicao.Should().BeTrue();
    }

    [Fact]
    public void Assumir_OutraPessoaDuranteSubstituicao_Recusa()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);

        Result<AtribuicaoDoJulgamento> resultado = _teste.Assumir(_teste.Vice);

        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.JaAtribuido);
        _teste.Julgamento.Atribuicoes.Should().ContainSingle();
    }

    [Fact]
    public void Assumir_TitularRetornaERecursoFoiAtribuidoAOutraPessoa_Recusa()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Atribuir(_teste.Vice);

        Result<AtribuicaoDoJulgamento> resultado = _teste.Julgamento.Assumir(_teste.Atuacao(_teste.Integrante, 4));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.JaAtribuido);
        _teste.Julgamento.AtribuicaoVigente!.DesignacaoId.Should().Be(_teste.Vice.Id);
    }

    [Fact]
    public void DeQuemAssume_RecursoJaAtribuidoSemSubstituicao_NaoCriaASucessao()
    {
        _teste.Assumir(_teste.Integrante);

        Action criar = () => AtribuicaoDoJulgamento.DeQuemAssume(
            _teste.Julgamento, _teste.Vice.Id, _teste.Vice.Pessoa, porSubstituicao: false, DateTimeOffset.UtcNow);

        criar.Should().Throw<InvalidOperationException>();
    }
}

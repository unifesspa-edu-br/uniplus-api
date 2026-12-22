namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class DistribuicaoDosCadastrosDaBancaTests
{
    [Theory]
    [InlineData("AUTOMATICA", FormaDeAtribuicaoAosAvaliadores.Automatica)]
    [InlineData("MANUAL", FormaDeAtribuicaoAosAvaliadores.Manual)]
    [InlineData("ESCOLHA_DO_AVALIADOR", FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador)]
    public void Criar_ValoresValidos_ConservaDeclaracao(string codigo, FormaDeAtribuicaoAosAvaliadores esperada)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(1, codigo, null, "Entrevista 1");
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().Be(1);
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().Be(esperada);
    }

    [Fact]
    public void Criar_CamposAusentes_AceitaAusencia()
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, null, null, "Entrevista 1");
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
        resultado.Value.CriterioDeAtribuicaoDoRecurso.Should().BeNull();
    }

    [Theory(DisplayName = "Os três critérios de atribuição do recurso são aceitos e conservados")]
    [InlineData("PREFERIR_QUEM_AVALIOU", CriterioDeAtribuicaoDoRecurso.PreferirQuemAvaliou)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador)]
    [InlineData("SEM_PREFERENCIA", CriterioDeAtribuicaoDoRecurso.SemPreferencia)]
    public void Criar_CriterioConhecido_ConservaDeclaracao(string codigo, CriterioDeAtribuicaoDoRecurso esperado) =>
        DistribuicaoDosCadastrosDaBanca.Criar(null, null, codigo, "Entrevista 1").Value!.CriterioDeAtribuicaoDoRecurso.Should().Be(esperado);

    [Theory]
    [InlineData(0, "0")]
    [InlineData(-1, "-1")]
    [InlineData(1.5, "1,5")]
    [InlineData(2147483648, "2147483648")]
    public void Criar_LimiteInvalidoEFormaDesconhecida_AcumulaRecusas(double limite, string textoDoLimite)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar((decimal)limite, "DESCONHECIDA", "EXIGIR_MESMA_COMPOSICAO", "Entrevista 1");
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"{textoDoLimite}\" informado na banca \"Entrevista 1\" não é aceito. Informe um número inteiro maior que zero."),
            ("formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, "A forma de atribuição \"DESCONHECIDA\" informada na banca \"Entrevista 1\" não é aceita. Use automática, manual ou escolha pelo avaliador."),
            ("criterioDeAtribuicaoDoRecurso", BancaErrorCodes.CriterioDeAtribuicaoDoRecursoInvalido, "O critério de atribuição do recurso informado na banca \"Entrevista 1\" não é aceito. Use preferir quem avaliou, somente outro avaliador ou sem preferência."));
    }

    [Fact]
    public void Criar_FormaMuitoLonga_CitaNoMaximoSessentaCaracteres()
    {
        string longa = new('x', 200);
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, longa, null, "Entrevista 1");
        string mensagem = resultado.Errors.Should().ContainSingle().Subject.Error.Message;
        mensagem.Should().Contain(new string('x', 59) + "…").And.NotContain(new string('x', 60));
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using Xunit;

public sealed class HistoricoDaInscricaoTests
{
    [Fact(DisplayName = "O texto gerado do registro de resposta não traz o valor respondido")]
    public void ToString_RegistroComValor_NaoExpoeOValor()
    {
        var historico = new HistoricoDaResposta { DadoCodigo = "NOME_MAE", ValorJson = "\"Maria Drumond\"" };

        historico.ToString().Should().Contain(historico.Id.ToString()).And.NotContain("Maria");
    }

    [Theory]
    [InlineData(OperacaoDoHistoricoDaResposta.Gravado, true, false, true)]
    [InlineData(OperacaoDoHistoricoDaResposta.Gravado, false, true, true)]
    [InlineData(OperacaoDoHistoricoDaResposta.Gravado, false, false, false)]
    [InlineData(OperacaoDoHistoricoDaResposta.Gravado, true, true, false)]
    [InlineData(OperacaoDoHistoricoDaResposta.Removido, false, false, true)]
    [InlineData(OperacaoDoHistoricoDaResposta.Removido, true, false, false)]
    [InlineData(OperacaoDoHistoricoDaResposta.Removido, false, true, false)]
    [InlineData(OperacaoDoHistoricoDaResposta.Removido, true, true, false)]
    public void Conferir_OperacaoEValores_ExigeValorCompativel(OperacaoDoHistoricoDaResposta operacao, bool json, bool cifra, bool valido)
    {
        var historico = new HistoricoDaResposta
        {
            Autoria = AutoriaDoHistorico.Sistema,
            Operacao = operacao,
            ValorJson = json ? "42" : null,
            ValorCifrado = cifra ? [1] : null,
        };
        Action conferir = historico.Conferir;
        if (valido) conferir.Should().NotThrow();
        else conferir.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(AutoriaDoHistorico.Sistema, null, true)]
    [InlineData(AutoriaDoHistorico.Servidor, null, false)]
    [InlineData(AutoriaDoHistorico.PessoaCandidata, " ", false)]
    [InlineData(AutoriaDoHistorico.Servidor, "conta", true)]
    [InlineData(AutoriaDoHistorico.PessoaCandidata, "conta", true)]
    public void Conferir_AutoriaEConta_AplicaRegraNosDoisHistoricos(AutoriaDoHistorico autoria, string? conta, bool valido)
    {
        var resposta = new HistoricoDaResposta { Autoria = autoria, Conta = conta, Operacao = OperacaoDoHistoricoDaResposta.Removido };
        var documento = new HistoricoDoDocumento { Autoria = autoria, Conta = conta, Operacao = OperacaoDoHistoricoDoDocumento.Enviado };
        Action conferirResposta = resposta.Conferir;
        Action conferirDocumento = documento.Conferir;
        if (valido)
        {
            conferirResposta.Should().NotThrow();
            conferirDocumento.Should().NotThrow();
        }
        else
        {
            conferirResposta.Should().Throw<InvalidOperationException>();
            conferirDocumento.Should().Throw<InvalidOperationException>();
        }
    }
}
